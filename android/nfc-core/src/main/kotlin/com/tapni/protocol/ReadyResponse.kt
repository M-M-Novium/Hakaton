package com.tapni.protocol

import java.nio.ByteBuffer
import java.util.UUID

/** A confirmed answer the user chose to hand over: `submission_id` and the exact JSON text. */
data class ReadyResponse(val submissionId: UUID, val json: String) {
    init {
        require(json.toByteArray(Charsets.UTF_8).size in 1..ApduProtocol.MAX_PAYLOAD) { "PAYLOAD_TOO_LARGE" }
    }
}

/**
 * Holds at most one response the phone offers to a terminal (contracts/nfc-apdu.md, "Jedno prislanjanje").
 * The app offers it when the "Prisloni telefon" screen opens and withdraws it when the screen closes.
 */
class ReadyResponseSlot {
    private var ready: ReadyResponse? = null

    /** Called once per response, after the terminal acknowledged it, on the HCE worker thread. */
    @Volatile var onDelivered: (UUID) -> Unit = {}

    @Synchronized fun offer(response: ReadyResponse) {
        ready = response
    }

    @Synchronized fun withdraw() {
        ready = null
    }

    @Synchronized fun current(): ReadyResponse? = ready

    internal fun markDelivered(submissionId: UUID): Boolean {
        val cleared = synchronized(this) {
            (ready?.submissionId == submissionId).also { if (it) ready = null }
        }
        // Outside the lock: the listener may write history to disk.
        if (cleared) onDelivered(submissionId)
        return cleared
    }
}

/**
 * Card side of the one-tap flow: answers the terminal's reads from [slot] and never accepts a request.
 * One instance per HCE service; [deactivate] ends the current contact.
 */
class CardResponder(private val slot: ReadyResponseSlot) {
    private var selected = false
    private var outgoing: Pair<TransferMetadata, List<Fragment>>? = null

    fun deactivate() {
        selected = false
        outgoing = null
    }

    fun process(raw: ByteArray): ByteArray {
        val command = try {
            ApduCodec.parseCommand(raw)
        } catch (_: IllegalArgumentException) {
            return status(ApduProtocol.WRONG_LENGTH)
        }
        if (command.cla == 0 && command.ins == ApduProtocol.SELECT) return select(command)
        if (command.cla != ApduProtocol.CLA) return status(ApduProtocol.UNSUPPORTED_CLA)
        if (!selected) return status(ApduProtocol.CONDITIONS)
        if (command.p1 != 0 || command.p2 != 0 || command.le != null) return status(ApduProtocol.WRONG_PARAMS)
        return try {
            dispatch(command)
        } catch (_: IllegalArgumentException) {
            status(ApduProtocol.WRONG_PARAMS)
        } catch (_: IllegalStateException) {
            status(ApduProtocol.CONDITIONS)
        }
    }

    private fun select(command: Command): ByteArray {
        if (command.p1 != 4 || command.p2 != 0 || !command.data.contentEquals(ApduProtocol.AID)) {
            return status(ApduProtocol.NOT_FOUND)
        }
        selected = true
        outgoing = null
        return ApduCodec.response(byteArrayOf(ApduProtocol.VERSION.toByte()))
    }

    private fun dispatch(command: Command): ByteArray = when (command.ins) {
        ApduProtocol.GET_CAPABILITIES -> {
            require(command.data.isEmpty())
            ApduCodec.response(
                ByteBuffer.allocate(7)
                    .put(ApduProtocol.VERSION.toByte())
                    .putShort(ApduProtocol.CHUNK_SIZE.toShort())
                    .putInt(ApduProtocol.MAX_PAYLOAD)
                    .array(),
            )
        }
        ApduProtocol.GET_STATUS -> {
            require(command.data.isEmpty())
            val ready = slot.current()
            val state = if (ready == null) STATE_NOTHING else STATE_RESPONSE_READY
            val id = ready?.let { ApduProtocol.uuidBytes(it.submissionId) } ?: ByteArray(16)
            ApduCodec.response(byteArrayOf(state.toByte()) + id)
        }
        ApduProtocol.GET_RESPONSE_INFO -> {
            require(command.data.isEmpty())
            val ready = checkNotNull(slot.current()) { "NO_RESPONSE" }
            val transfer = MessageChunker().split(ready.submissionId, ready.json.toByteArray(Charsets.UTF_8))
            outgoing = transfer
            ApduCodec.response(transfer.first.encode())
        }
        ApduProtocol.READ_CHUNK -> {
            require(command.data.size == 18)
            val (meta, fragments) = stillOffered()
            val buffer = ByteBuffer.wrap(command.data)
            val transferId = ByteArray(16).also { buffer.get(it) }
            require(ApduProtocol.uuid(transferId) == meta.transferId)
            val index = buffer.short.toInt() and 0xFFFF
            require(index in fragments.indices)
            ApduCodec.response(fragments[index].bytes)
        }
        ApduProtocol.ACK_RESPONSE -> {
            require(command.data.size == 32)
            val (meta, _) = stillOffered()
            val submissionId = ApduProtocol.uuid(command.data.copyOfRange(0, 16))
            val transferId = ApduProtocol.uuid(command.data.copyOfRange(16, 32))
            require(submissionId == meta.requestId && transferId == meta.transferId)
            outgoing = null
            check(slot.markDelivered(submissionId)) { "RESPONSE_WITHDRAWN" }
            ApduCodec.response()
        }
        ApduProtocol.ABORT_TRANSFER -> {
            require(command.data.isEmpty())
            outgoing = null
            ApduCodec.response()
        }
        // BEGIN_REQUEST, WRITE_CHUNK and COMMIT_REQUEST belonged to the two-tap probe; the phone only answers now.
        else -> status(ApduProtocol.UNSUPPORTED_INS)
    }

    /** The transfer in progress, as long as the user has not withdrawn or replaced its response. */
    private fun stillOffered(): Pair<TransferMetadata, List<Fragment>> {
        val transfer = checkNotNull(outgoing) { "NO_RESPONSE_TRANSFER" }
        if (slot.current()?.submissionId != transfer.first.requestId) {
            outgoing = null
            throw IllegalStateException("RESPONSE_WITHDRAWN")
        }
        return transfer
    }

    private fun status(word: Int) = ApduCodec.response(status = word)

    companion object {
        const val STATE_NOTHING = 0
        const val STATE_RESPONSE_READY = 2
    }
}
