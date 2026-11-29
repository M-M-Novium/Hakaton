package com.tapni.prepared

import com.tapni.protocol.ApduChannel
import com.tapni.protocol.CardResponder
import com.tapni.protocol.ReadOutcome
import com.tapni.protocol.ReadyResponseSlot
import com.tapni.protocol.SubmissionReader
import org.json.JSONObject
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNotEquals
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test
import java.util.UUID

class HandOverTest {
    private val store = MemoryPreparedStore()
    private val history = mutableListOf<HistoryEntry>()
    private val slot = ReadyResponseSlot()
    private val card = CardResponder(slot)
    private val responses = PreparedResponses(store, clock = { 1_000L })
    private val handOver = HandOver(store, { history += it }, slot, clock = { 2_000L })

    private val enrolment = prepared("Upis na master", createdAt = 10)
    private val thesis = prepared("Prijava teme", createdAt = 20)

    init {
        store.put(enrolment)
        store.put(thesis)
    }

    /** A terminal tap; [take] decides whether the terminal acknowledges (server verdict). */
    private fun terminalTap(take: Boolean = true): ReadOutcome {
        val channel = object : ApduChannel {
            override val maxTransceiveLength = 261
            override fun transceive(command: ByteArray) = card.process(command)
        }
        val outcome = SubmissionReader().read(channel) { _, _ -> take }
        card.deactivate()
        return outcome
    }

    @Test fun `terminal reads only the response chosen on the hand-over screen`() {
        handOver.open(thesis.submissionId)

        val outcome = terminalTap()

        assertTrue(outcome is ReadOutcome.Received)
        outcome as ReadOutcome.Received
        assertEquals(thesis.submissionId, outcome.submissionId)
        assertEquals(thesis.payloadJson, outcome.json)
    }

    @Test fun `nothing is offered before the screen opens or after it closes`() {
        assertEquals(ReadOutcome.NothingReady, terminalTap())

        handOver.open(enrolment.submissionId)
        handOver.close()

        assertEquals(ReadOutcome.NothingReady, terminalTap())
        assertEquals(listOf(enrolment, thesis).map { it.submissionId }.toSet(), store.all().map { it.submissionId }.toSet())
    }

    @Test fun `choosing another response replaces the offered one`() {
        handOver.open(enrolment.submissionId)
        handOver.open(thesis.submissionId)

        val outcome = terminalTap() as ReadOutcome.Received

        assertEquals(thesis.submissionId, outcome.submissionId)
    }

    @Test fun `delivered response moves to history without field values`() {
        handOver.open(enrolment.submissionId)

        terminalTap()

        assertNull(store.get(enrolment.submissionId))
        assertEquals(HandOverState.Delivered(enrolment.submissionId), handOver.state.value)
        val entry = history.single()
        assertEquals(enrolment.submissionId, entry.submissionId)
        assertEquals("Upis na master", entry.processName)
        assertEquals(2_000L, entry.submittedAtMillis)
        assertEquals(listOf("personal.first_name", "contact.email"), entry.fieldKeys)
        assertFalse(entry.toString().contains("Đurđa"))
        assertEquals(ReadOutcome.NothingReady, terminalTap())
    }

    @Test fun `leaving the screen after delivery keeps the delivered state until dismissed`() {
        handOver.open(enrolment.submissionId)
        terminalTap()

        handOver.close()
        val afterLeaving = handOver.state.value
        handOver.dismiss()

        assertEquals(HandOverState.Delivered(enrolment.submissionId), afterLeaving)
        assertEquals(HandOverState.Idle, handOver.state.value)
    }

    @Test fun `response the terminal did not take stays prepared and offered`() {
        handOver.open(enrolment.submissionId)

        terminalTap(take = false)

        assertEquals(enrolment, store.get(enrolment.submissionId))
        assertEquals(HandOverState.Offering(enrolment.submissionId), handOver.state.value)
        assertTrue(history.isEmpty())
    }

    @Test fun `opening a response that no longer exists offers nothing`() {
        assertFalse(handOver.open(UUID.randomUUID()))
        assertEquals(HandOverState.Idle, handOver.state.value)
        assertEquals(ReadOutcome.NothingReady, terminalTap())
    }

    @Test fun `list shows newest first`() {
        assertEquals(listOf(thesis, enrolment), responses.list())
    }

    @Test fun `deleting the offered response withdraws it`() {
        handOver.open(enrolment.submissionId)

        handOver.delete(enrolment.submissionId)

        assertNull(store.get(enrolment.submissionId))
        assertEquals(ReadOutcome.NothingReady, terminalTap())
    }

    @Test fun `editing a response gives it a new submission id and drops the old one`() {
        val editedPayload = JSONObject(enrolment.payloadJson)
            .put("values", JSONObject().put("personal.first_name", "Mila").put("contact.email", "mila@example.com"))
            .toString()

        val edited = responses.replace(enrolment.submissionId, editedPayload)

        assertNotEquals(enrolment.submissionId, edited.submissionId)
        assertEquals(edited.submissionId.toString(), JSONObject(edited.payloadJson).getString("submission_id"))
        assertEquals("Mila", JSONObject(edited.payloadJson).getJSONObject("values").getString("personal.first_name"))
        assertEquals(1_000L, edited.createdAtMillis)
        assertNull(store.get(enrolment.submissionId))
        assertEquals(edited, store.get(edited.submissionId))
    }

    private fun prepared(processName: String, createdAt: Long): PreparedResponse {
        val id = UUID.randomUUID()
        val payload = JSONObject()
            .put("v", 1)
            .put("submission_id", id.toString())
            .put("process_id", "0193f2a4-8a00-7c10-9e00-112233445566")
            .put("values", JSONObject().put("personal.first_name", "Đurđa").put("contact.email", "djurdja@example.com"))
            .toString()
        return PreparedResponse(id, "0193f2a4-8a00-7c10-9e00-112233445566", "Fakultet – simulacija", processName, payload, "[]", createdAt)
    }

    private class MemoryPreparedStore : PreparedResponseStore {
        private val items = linkedMapOf<UUID, PreparedResponse>()
        override fun all() = items.values.sortedByDescending { it.createdAtMillis }
        override fun get(id: UUID) = items[id]
        override fun put(response: PreparedResponse) {
            items[response.submissionId] = response
        }
        override fun delete(id: UUID) {
            items.remove(id)
        }
    }
}
