package com.tapni.terminal

import com.tapni.protocol.ApduChannel
import com.tapni.protocol.ApduProtocol
import com.tapni.protocol.CardResponder
import com.tapni.protocol.ReadFailure
import com.tapni.protocol.ReadOutcome
import com.tapni.protocol.ReadyResponse
import com.tapni.protocol.ReadyResponseSlot
import okhttp3.mockwebserver.MockResponse
import okhttp3.mockwebserver.MockWebServer
import okhttp3.mockwebserver.SocketPolicy
import org.junit.After
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Before
import org.junit.Test
import java.io.IOException
import java.util.UUID

class TerminalTapTest {
    private val server = MockWebServer()
    private val submissionId = UUID.fromString("0193f2a5-2c10-7b4d-8e53-6f7081920314")
    private val json = """{"v":1,"submission_id":"$submissionId","process_id":"p","values":{"personal.first_name":"Đurđa"}}"""
    private val phone = ReadyResponseSlot()
    private val delivered = mutableListOf<UUID>()
    private val card = CardResponder(phone)
    private var settings: TerminalSettings? = null

    @Before fun start() {
        server.start()
        settings = TerminalSettings(server.url("/").toString(), "desk-secret")
        phone.onDelivered = { delivered += it }
    }

    @After fun stop() {
        server.shutdown()
    }

    private inner class Contact(private val dropAck: Boolean = false) : ApduChannel {
        var commands = 0
        override val maxTransceiveLength = 261
        override fun transceive(command: ByteArray): ByteArray {
            commands++
            if (dropAck && (command[1].toInt() and 0xFF) == ApduProtocol.ACK_RESPONSE) throw IOException("Tag was lost")
            return card.process(command)
        }
    }

    private fun tap(contact: Contact = Contact()): Pair<TerminalScreen, List<TerminalScreen>> {
        val progress = mutableListOf<TerminalScreen>()
        val screen = TerminalTap(SubmissionClient()) { settings }.handle(contact) { progress += it }
        card.deactivate()
        return screen to progress
    }

    private fun accepted(duplicate: Boolean = false) = MockResponse()
        .setHeader("Content-Type", "application/json")
        .setBody("""{"status":"accepted","submission_id":"$submissionId","received_at":"2026-11-29T09:02:41.118Z","duplicate":$duplicate}""")

    private fun problem(status: Int, code: String) = MockResponse()
        .setResponseCode(status)
        .setHeader("Content-Type", "application/problem+json")
        .setBody("""{"title":"x","status":$status,"code":"$code"}""")

    @Test fun `accepted response is sent once unchanged with the desk key and the phone is acknowledged`() {
        phone.offer(ReadyResponse(submissionId, json))
        server.enqueue(accepted())

        val (screen, progress) = tap()

        assertEquals(TerminalScreen.Submitted(duplicate = false), screen)
        assertEquals(listOf(TerminalScreen.Reading, TerminalScreen.Sending), progress)
        assertEquals(listOf(submissionId), delivered)
        val request = server.takeRequest()
        assertEquals("POST /api/terminal/submissions HTTP/1.1", request.requestLine)
        assertEquals("desk-secret", request.getHeader("X-Desk-Key"))
        assertEquals(json, request.body.readUtf8())
        assertEquals(1, server.requestCount)
    }

    @Test fun `failed verification is a verdict, so the phone is acknowledged`() {
        phone.offer(ReadyResponse(submissionId, json))
        server.enqueue(problem(422, "invalid_submission"))

        assertEquals(TerminalScreen.Rejected, tap().first)
        assertEquals(listOf(submissionId), delivered)
    }

    @Test fun `process of another desk and closed submission get their own screens`() {
        server.enqueue(problem(404, "process_not_found"))
        server.enqueue(problem(409, "submission_closed"))
        server.enqueue(problem(400, "invalid_request"))

        val screens = List(3) {
            phone.offer(ReadyResponse(UUID.randomUUID(), json))
            tap().first
        }

        assertEquals(
            listOf(TerminalScreen.NotHandledHere, TerminalScreen.AlreadyProcessed, TerminalScreen.Error(TerminalProblem.Unreadable)),
            screens,
        )
    }

    @Test fun `unreachable server leaves the response ready on the phone and is not retried`() {
        phone.offer(ReadyResponse(submissionId, json))
        server.enqueue(MockResponse().setSocketPolicy(SocketPolicy.DISCONNECT_AT_START))

        val (screen, _) = tap()

        assertEquals(TerminalScreen.Error(TerminalProblem.ServerUnavailable), screen)
        assertEquals(ReadyResponse(submissionId, json), phone.current())
        assertTrue(delivered.isEmpty())
        assertEquals(1, server.requestCount)
    }

    @Test fun `server error is not a verdict`() {
        phone.offer(ReadyResponse(submissionId, json))
        server.enqueue(MockResponse().setResponseCode(503))

        assertEquals(TerminalScreen.Error(TerminalProblem.ServerUnavailable), tap().first)
        assertEquals(ReadyResponse(submissionId, json), phone.current())
    }

    @Test fun `a 404 without the contract code means a wrong address, not a rejection`() {
        phone.offer(ReadyResponse(submissionId, json))
        server.enqueue(MockResponse().setResponseCode(404).setBody("Not Found"))

        assertEquals(TerminalScreen.Error(TerminalProblem.ServerUnavailable), tap().first)
        assertEquals(ReadyResponse(submissionId, json), phone.current())
    }

    @Test fun `wrong desk key leaves the response ready on the phone`() {
        phone.offer(ReadyResponse(submissionId, json))
        server.enqueue(MockResponse().setResponseCode(401))

        assertEquals(TerminalScreen.Error(TerminalProblem.NotConfigured), tap().first)
        assertEquals(ReadyResponse(submissionId, json), phone.current())
    }

    @Test fun `terminal without settings does not touch the phone`() {
        settings = null
        phone.offer(ReadyResponse(submissionId, json))
        val contact = Contact()

        assertEquals(TerminalScreen.Error(TerminalProblem.NotConfigured), tap(contact).first)
        assertEquals(0, contact.commands)
    }

    @Test fun `phone without a ready response sends nothing to the server`() {
        assertEquals(TerminalScreen.NothingReady, tap().first)
        assertEquals(0, server.requestCount)
    }

    @Test fun `content that is not a JSON object is not sent or acknowledged`() {
        phone.offer(ReadyResponse(submissionId, "[1,2,3]"))

        assertEquals(TerminalScreen.Error(TerminalProblem.Unreadable), tap().first)
        assertEquals(0, server.requestCount)
        assertTrue(delivered.isEmpty())
    }

    @Test fun `phone moved away after the verdict gets the same response through again as a duplicate`() {
        phone.offer(ReadyResponse(submissionId, json))
        server.enqueue(accepted())
        server.enqueue(accepted(duplicate = true))

        val first = tap(Contact(dropAck = true)).first
        val second = tap().first

        assertEquals(TerminalScreen.Submitted(duplicate = false), first)
        assertEquals(TerminalScreen.Submitted(duplicate = true), second)
        assertEquals(listOf(submissionId), delivered)
        assertNull(phone.current())
    }

    @Test fun `every read failure maps to a screen`() {
        val expected = mapOf(
            ReadFailure.ContactLost to TerminalScreen.Error(TerminalProblem.ContactLost),
            ReadFailure.Withdrawn to TerminalScreen.Error(TerminalProblem.ContactLost),
            ReadFailure.NotTapni to TerminalScreen.Error(TerminalProblem.NotTapni),
            ReadFailure.Incompatible to TerminalScreen.Error(TerminalProblem.Incompatible),
            ReadFailure.Corrupted to TerminalScreen.Error(TerminalProblem.Unreadable),
            ReadFailure.ProtocolError to TerminalScreen.Error(TerminalProblem.Unreadable),
            ReadFailure.Refused to TerminalScreen.Error(TerminalProblem.Unreadable),
        )

        assertEquals(expected.keys, ReadFailure.entries.toSet())
        expected.forEach { (failure, screen) ->
            assertEquals(failure.name, screen, TerminalTap.screenFor(ReadOutcome.Failed(failure), sent = null))
        }
    }

    @Test fun `every screen has a title and no screen shows submission content`() {
        val screens = listOf(
            TerminalScreen.Waiting, TerminalScreen.Reading, TerminalScreen.Sending, TerminalScreen.Submitted(false),
            TerminalScreen.Submitted(true), TerminalScreen.Rejected, TerminalScreen.NotHandledHere,
            TerminalScreen.AlreadyProcessed, TerminalScreen.NothingReady,
        ) + TerminalProblem.entries.map(TerminalScreen::Error)

        screens.forEach { screen ->
            val text = TerminalTexts.of(screen)
            assertTrue(screen.toString(), text.title.isNotBlank())
            assertTrue(screen.toString(), "Đurđa" !in text.title + text.hint)
        }
    }
}
