package com.tapni

import com.tapni.protocol.ApduChannel
import com.tapni.protocol.ApduCodec
import com.tapni.protocol.ApduProtocol
import com.tapni.protocol.CardResponder
import com.tapni.protocol.ReadFailure
import com.tapni.protocol.ReadOutcome
import com.tapni.protocol.ReadyResponse
import com.tapni.protocol.ReadyResponseSlot
import com.tapni.protocol.SubmissionReader
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test
import java.io.IOException
import java.util.UUID

class OneTapTransferTest {
    private val submissionId = UUID.fromString("0193f2a4-1111-7c10-9e00-112233445566")
    private val json = """{"submission_id":"$submissionId","values":{"personal.first_name":"Ćirilo 🚀 Чачак"}}"""
    private val slot = ReadyResponseSlot()
    private val delivered = mutableListOf<UUID>()
    private val responder = CardResponder(slot)

    init {
        slot.onDelivered = { delivered += it }
    }

    /** Wires the reader straight to the card side; [beforeCommand] lets a test interfere mid-tap. */
    private inner class DirectChannel(
        override val maxTransceiveLength: Int = 261,
        private val beforeCommand: (ins: Int, count: Int) -> Unit = { _, _ -> },
    ) : ApduChannel {
        val sentInstructions = mutableListOf<Int>()

        override fun transceive(command: ByteArray): ByteArray {
            val ins = command[1].toInt() and 0xFF
            beforeCommand(ins, sentInstructions.count { it == ins })
            sentInstructions += ins
            return responder.process(command)
        }
    }

    private fun tap(channel: DirectChannel = DirectChannel(), accept: (UUID, String) -> Boolean = { _, _ -> true }): ReadOutcome {
        val outcome = SubmissionReader().read(channel, accept)
        responder.deactivate()
        return outcome
    }

    @Test
    fun `reads a ready response without knowing its id in advance`() {
        slot.offer(ReadyResponse(submissionId, json))
        val stored = mutableListOf<Pair<UUID, String>>()

        val outcome = tap { id, text -> stored += id to text; true }

        assertEquals(ReadOutcome.Received(submissionId, json, acknowledged = true), outcome)
        assertEquals(listOf(submissionId to json), stored)
    }

    @Test
    fun `acknowledgement clears the slot and reports delivery once`() {
        slot.offer(ReadyResponse(submissionId, json))

        tap()

        assertNull(slot.current())
        assertEquals(listOf(submissionId), delivered)
        assertEquals(ReadOutcome.NothingReady, tap())
    }

    @Test
    fun `phone without a ready response reports nothing ready and sends nothing`() {
        val channel = DirectChannel()

        val outcome = tap(channel)

        assertEquals(ReadOutcome.NothingReady, outcome)
        assertEquals(listOf(ApduProtocol.SELECT, ApduProtocol.GET_CAPABILITIES, ApduProtocol.GET_STATUS), channel.sentInstructions)
    }

    @Test
    fun `withdrawn response is no longer offered`() {
        slot.offer(ReadyResponse(submissionId, json))
        slot.withdraw()

        assertEquals(ReadOutcome.NothingReady, tap())
        assertTrue(delivered.isEmpty())
    }

    @Test
    fun `response withdrawn in the middle of a tap is not read or acknowledged`() {
        slot.offer(ReadyResponse(submissionId, json))
        val channel = DirectChannel { ins, count -> if (ins == ApduProtocol.READ_CHUNK && count == 0) slot.withdraw() }
        var accepted = false

        val outcome = tap(channel) { _, _ -> accepted = true; true }

        assertEquals(ReadOutcome.Failed(ReadFailure.Withdrawn), outcome)
        assertFalse(accepted)
        assertTrue(delivered.isEmpty())
    }

    @Test
    fun `lost acknowledgement leaves the response ready for the next tap`() {
        slot.offer(ReadyResponse(submissionId, json))
        val lossyChannel = DirectChannel { ins, _ -> if (ins == ApduProtocol.ACK_RESPONSE) throw IOException("Tag was lost") }

        val first = tap(lossyChannel)
        val second = tap()

        assertEquals(ReadOutcome.Received(submissionId, json, acknowledged = false), first)
        assertEquals(ReadOutcome.Received(submissionId, json, acknowledged = true), second)
        assertEquals(listOf(submissionId), delivered)
    }

    @Test
    fun `contact lost while reading is reported and the response stays ready`() {
        slot.offer(ReadyResponse(submissionId, json))
        val channel = DirectChannel { ins, _ -> if (ins == ApduProtocol.READ_CHUNK) throw IOException("Tag was lost") }

        assertEquals(ReadOutcome.Failed(ReadFailure.ContactLost), tap(channel))
        assertEquals(ReadyResponse(submissionId, json), slot.current())
    }

    @Test
    fun `content the terminal refuses to store is not acknowledged`() {
        slot.offer(ReadyResponse(submissionId, json))

        val outcome = tap { _, _ -> false }

        assertEquals(ReadOutcome.Failed(ReadFailure.Refused), outcome)
        assertEquals(ReadyResponse(submissionId, json), slot.current())
        assertTrue(delivered.isEmpty())
    }

    @Test
    fun `large response is split into chunks that fit the reader`() {
        val bigJson = """{"submission_id":"$submissionId","text":"${"Ž".repeat(3000)}"}"""
        slot.offer(ReadyResponse(submissionId, bigJson))
        val channel = DirectChannel(maxTransceiveLength = 261)

        val outcome = tap(channel)

        assertEquals(ReadOutcome.Received(submissionId, bigJson, acknowledged = true), outcome)
        assertTrue(channel.sentInstructions.count { it == ApduProtocol.READ_CHUNK } > 1)
    }

    @Test
    fun `reader too small for protocol chunks is reported as incompatible`() {
        slot.offer(ReadyResponse(submissionId, json))

        assertEquals(ReadOutcome.Failed(ReadFailure.Incompatible), tap(DirectChannel(maxTransceiveLength = 100)))
    }

    @Test
    fun `card that is not TapNi is reported as such`() {
        val foreignCard = object : ApduChannel {
            override val maxTransceiveLength = 261
            override fun transceive(command: ByteArray) = ApduCodec.response(status = ApduProtocol.NOT_FOUND)
        }

        assertEquals(ReadOutcome.Failed(ReadFailure.NotTapni), SubmissionReader().read(foreignCard) { _, _ -> true })
    }

    @Test
    fun `card side no longer accepts requests from the terminal`() {
        responder.process(ApduCodec.select())

        val reply = ApduCodec.parseResponse(responder.process(ApduCodec.command(ApduProtocol.BEGIN_REQUEST, ByteArray(73))))

        assertEquals(ApduProtocol.UNSUPPORTED_INS, reply.status)
    }

    @Test
    fun `status before selecting the application is refused`() {
        slot.offer(ReadyResponse(submissionId, json))

        val reply = ApduCodec.parseResponse(responder.process(ApduCodec.command(ApduProtocol.GET_STATUS)))

        assertEquals(ApduProtocol.CONDITIONS, reply.status)
    }

    @Test(expected = IllegalArgumentException::class)
    fun `slot refuses a response larger than the protocol allows`() {
        slot.offer(ReadyResponse(submissionId, "x".repeat(ApduProtocol.MAX_PAYLOAD + 1)))
    }
}
