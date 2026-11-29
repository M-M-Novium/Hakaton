package com.tapni.protocol

import java.io.IOException
import java.nio.ByteBuffer
import java.nio.charset.CharacterCodingException
import java.util.UUID

sealed interface ReadOutcome {
    /** The phone had nothing to hand over (no "Prisloni telefon" screen open). */
    data object NothingReady : ReadOutcome

    /**
     * The terminal handled the response (sent it to the server). When [acknowledged] is false the phone did not hear the ACK and still
     * offers it, so the next tap reads it again; the server accepts the repeat by `submission_id`.
     */
    data class Received(val submissionId: UUID, val json: String, val acknowledged: Boolean) : ReadOutcome

    data class Failed(val reason: ReadFailure) : ReadOutcome
}

enum class ReadFailure {
    /** Phones moved apart; the phone still offers the response. */
    ContactLost,

    /** The card does not have the TapNi application. */
    NotTapni,

    /** Other protocol version, or this reader cannot carry a full chunk. */
    Incompatible,

    /** The user closed the screen (or chose another response) during the tap. */
    Withdrawn,

    /** Length, checksum or UTF-8 did not match the metadata. */
    Corrupted,

    /** The terminal did not take the response (no server verdict, or content it cannot send); nothing was acknowledged. */
    Refused,

    /** Any other unexpected answer from the phone. */
    ProtocolError,
}

/**
 * Terminal side of the one-tap flow (contracts/nfc-apdu.md): reads whatever response the phone offers, without
 * knowing its `submission_id` in advance, and acknowledges it only when the caller says the response was taken.
 */
class SubmissionReader {
    /**
     * [handle] runs while the phone is still in contact and returns true when the phone may treat the response as
     * handed over (the terminal sends it to the server and returns true on a verdict). Exceptions from [handle] propagate.
     */
    fun read(channel: ApduChannel, handle: (submissionId: UUID, json: String) -> Boolean): ReadOutcome {
        val (meta, json) = try {
            fetch(channel) ?: return ReadOutcome.NothingReady
        } catch (_: IOException) {
            return ReadOutcome.Failed(ReadFailure.ContactLost)
        } catch (abort: ReadAbort) {
            return ReadOutcome.Failed(abort.reason)
        } catch (_: IllegalArgumentException) {
            return ReadOutcome.Failed(ReadFailure.ProtocolError)
        }

        if (!handle(meta.requestId, json)) return ReadOutcome.Failed(ReadFailure.Refused)

        val acknowledged = try {
            channel.call(ApduProtocol.ACK_RESPONSE, ApduProtocol.uuidBytes(meta.requestId) + ApduProtocol.uuidBytes(meta.transferId))
            true
        } catch (_: IOException) {
            false
        } catch (_: ReadAbort) {
            false
        }
        return ReadOutcome.Received(meta.requestId, json, acknowledged)
    }

    private fun fetch(channel: ApduChannel): Pair<TransferMetadata, String>? {
        val selected = ApduCodec.parseResponse(channel.transceive(ApduCodec.select()))
        if (selected.status != ApduProtocol.OK) throw ReadAbort(ReadFailure.NotTapni)

        val capabilities = channel.call(ApduProtocol.GET_CAPABILITIES)
        if (capabilities.size != 7 || capabilities[0].toInt() != ApduProtocol.VERSION) throw ReadAbort(ReadFailure.Incompatible)
        val peerChunkSize = ByteBuffer.wrap(capabilities, 1, 2).short.toInt() and 0xFFFF
        // A READ_CHUNK answer is one chunk plus the two status bytes.
        if (peerChunkSize !in 1..ApduProtocol.CHUNK_SIZE || peerChunkSize + 2 > channel.maxTransceiveLength) {
            throw ReadAbort(ReadFailure.Incompatible)
        }

        val status = channel.call(ApduProtocol.GET_STATUS)
        if (status.size != 17) throw ReadAbort(ReadFailure.ProtocolError)
        when (status[0].toInt() and 0xFF) {
            CardResponder.STATE_RESPONSE_READY -> Unit
            CardResponder.STATE_NOTHING -> return null
            else -> throw ReadAbort(ReadFailure.ProtocolError)
        }
        val offeredId = ApduProtocol.uuid(status.copyOfRange(1, 17))

        val meta = TransferMetadata.decode(channel.call(ApduProtocol.GET_RESPONSE_INFO, withdrawnOn = ApduProtocol.CONDITIONS))
        if (meta.requestId != offeredId || meta.chunkSize + 2 > channel.maxTransceiveLength) throw ReadAbort(ReadFailure.ProtocolError)

        val reassembler = MessageReassembler(meta)
        for (index in 0 until meta.totalChunks) {
            val request = ByteBuffer.allocate(18).put(ApduProtocol.uuidBytes(meta.transferId)).putShort(index.toShort()).array()
            val bytes = channel.call(ApduProtocol.READ_CHUNK, request, withdrawnOn = ApduProtocol.CONDITIONS)
            try {
                reassembler.add(Fragment(meta.transferId, index, bytes))
            } catch (_: IllegalArgumentException) {
                throw ReadAbort(ReadFailure.Corrupted)
            }
        }
        val json = try {
            ApduProtocol.decodeUtf8(reassembler.finish())
        } catch (_: IllegalArgumentException) {
            throw ReadAbort(ReadFailure.Corrupted)
        } catch (_: CharacterCodingException) {
            throw ReadAbort(ReadFailure.Corrupted)
        }
        return meta to json
    }

    private fun ApduChannel.call(ins: Int, data: ByteArray = byteArrayOf(), withdrawnOn: Int? = null): ByteArray {
        val response = ApduCodec.parseResponse(transceive(ApduCodec.command(ins, data)))
        return when (response.status) {
            ApduProtocol.OK -> response.data
            withdrawnOn -> throw ReadAbort(ReadFailure.Withdrawn)
            else -> throw ReadAbort(ReadFailure.ProtocolError)
        }
    }

    private class ReadAbort(val reason: ReadFailure) : Exception(reason.name)
}
