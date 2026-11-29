package com.tapni.terminal

import okhttp3.mockwebserver.MockResponse
import okhttp3.mockwebserver.MockWebServer
import okhttp3.mockwebserver.SocketPolicy
import org.junit.After
import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Before
import org.junit.Rule
import org.junit.Test
import org.junit.rules.TemporaryFolder
import java.util.UUID
import java.util.concurrent.CountDownLatch
import java.util.concurrent.ScheduledThreadPoolExecutor
import java.util.concurrent.TimeUnit

class SubmissionOutboxTest {
    @get:Rule val folder = TemporaryFolder()

    private val server = MockWebServer()
    private val firstId = UUID.fromString("0193f2a5-2c10-7b4d-8e53-6f7081920314")
    // Sorts before firstId, so the order test cannot pass by sorting on the id.
    private val secondId = UUID.fromString("0193f2a5-2c10-7b4d-8e53-6f7081920313")
    private fun submission(id: UUID) = """{"submission_id":"$id","process_id":"p","values":{"personal.first_name":"Đurđa"}}"""

    private lateinit var settings: TerminalSettings

    @Before fun start() {
        server.start()
        settings = TerminalSettings(server.url("/").toString(), "desk-secret")
    }

    @After fun stop() {
        server.shutdown()
    }

    private fun store() = FilePendingSubmissionStore(folder.root.resolve("outbox"))
    private fun outbox(store: PendingSubmissionStore = store(), current: TerminalSettings? = settings) =
        SubmissionOutbox(store, SubmissionClient()) { current }

    private fun accepted(id: UUID, duplicate: Boolean = false) = MockResponse()
        .setHeader("Content-Type", "application/json")
        .setBody("""{"status":"accepted","submission_id":"$id","received_at":"2026-11-29T09:02:41.118Z","duplicate":$duplicate}""")

    private fun problem(status: Int, code: String) = MockResponse()
        .setResponseCode(status)
        .setHeader("Content-Type", "application/problem+json")
        .setBody("""{"title":"x","status":$status,"code":"$code"}""")

    @Test fun `accepted submission is sent unchanged with the desk key and then deleted`() {
        server.enqueue(accepted(firstId))
        val outbox = outbox()
        outbox.accept(firstId, submission(firstId))

        val results = outbox.flush()

        assertEquals(listOf(Delivery(firstId, SendResult.Accepted(duplicate = false))), results.delivered)
        assertTrue(results.isDrained)
        val request = server.takeRequest()
        assertEquals("POST", request.method)
        assertEquals("/api/terminal/submissions", request.path)
        assertEquals("desk-secret", request.getHeader("X-Desk-Key"))
        assertTrue(request.getHeader("Content-Type")!!.startsWith("application/json"))
        assertEquals(submission(firstId), request.body.readUtf8())
        assertTrue(store().all().isEmpty())
    }

    @Test fun `rejected submission is reported and deleted`() {
        server.enqueue(problem(422, "invalid_submission"))
        val outbox = outbox()
        outbox.accept(firstId, submission(firstId))

        val results = outbox.flush()

        assertEquals(listOf(Delivery(firstId, SendResult.Rejected(Rejection.InvalidSubmission))), results.delivered)
        assertTrue(store().all().isEmpty())
    }

    @Test fun `each rejection code from the contract maps to its own outcome`() {
        val cases = listOf(
            problem(400, "invalid_request") to Rejection.Unreadable,
            problem(404, "process_not_found") to Rejection.ProcessNotHere,
            problem(409, "submission_closed") to Rejection.AlreadyProcessed,
        )
        cases.forEach { (response, _) -> server.enqueue(response) }

        val results = cases.map { SubmissionClient().send(settings, submission(firstId)) }

        assertEquals(cases.map { SendResult.Rejected(it.second) }, results)
    }

    @Test fun `unavailable server keeps the submission until it comes back and only one request succeeds`() {
        server.enqueue(MockResponse().setSocketPolicy(SocketPolicy.DISCONNECT_AT_START))
        server.enqueue(MockResponse().setResponseCode(503))
        server.enqueue(accepted(firstId))
        val outbox = outbox()
        outbox.accept(firstId, submission(firstId))

        val first = outbox.flush()
        val second = outbox.flush()
        val third = outbox.flush()

        assertTrue(first.delivered.isEmpty() && !first.isDrained)
        assertTrue(second.delivered.isEmpty() && !second.isDrained)
        assertEquals(listOf(Delivery(firstId, SendResult.Accepted(duplicate = false))), third.delivered)
        assertEquals(3, server.requestCount)
        assertTrue(store().all().isEmpty())
    }

    @Test fun `pending submissions are sent after a restart in the order they were read`() {
        outbox(current = null).apply {
            accept(firstId, submission(firstId))
            accept(secondId, submission(secondId))
        }
        server.enqueue(accepted(firstId))
        server.enqueue(accepted(secondId))

        val results = outbox().flush()

        assertEquals(listOf(firstId, secondId), results.delivered.map { it.submissionId })
        assertEquals(submission(firstId), server.takeRequest().body.readUtf8())
        assertEquals(submission(secondId), server.takeRequest().body.readUtf8())
    }

    @Test fun `wrong desk key keeps the submission for after the settings are fixed`() {
        server.enqueue(MockResponse().setResponseCode(401))
        val outbox = outbox()
        outbox.accept(firstId, submission(firstId))

        val results = outbox.flush()

        assertEquals(SendResult.NotConfigured, results.stoppedBy)
        assertEquals(listOf(firstId), store().all().map { it.submissionId })
    }

    @Test fun `terminal without settings sends nothing and keeps the submission`() {
        val outbox = outbox(current = null)
        outbox.accept(firstId, submission(firstId))

        val results = outbox.flush()

        assertEquals(SendResult.NotConfigured, results.stoppedBy)
        assertEquals(0, server.requestCount)
        assertEquals(1, store().all().size)
    }

    @Test fun `a 404 without the contract code is treated as a wrong address, not a rejection`() {
        server.enqueue(MockResponse().setResponseCode(404).setBody("Not Found"))

        assertEquals(SendResult.Unavailable, SubmissionClient().send(settings, submission(firstId)))
    }

    @Test fun `reading the same submission twice keeps one copy`() {
        val store = store()
        store.save(firstId, submission(firstId))
        store.save(firstId, submission(firstId))

        assertEquals(1, store.all().size)
    }

    @Test fun `a kick during a failing flush leaves a single retry scheduled`() {
        repeat(2) { server.enqueue(MockResponse().setResponseCode(503)) }
        val outbox = outbox()
        outbox.accept(firstId, submission(firstId))
        val executor = ScheduledThreadPoolExecutor(1).apply { removeOnCancelPolicy = true }
        val flushes = CountDownLatch(2)
        val runner = OutboxRunner(outbox, executor) { flushes.countDown() }

        runner.kick()
        runner.kick()

        assertTrue(flushes.await(5, TimeUnit.SECONDS))
        executor.submit {}.get(5, TimeUnit.SECONDS)
        assertEquals(1, executor.queue.size)
        executor.shutdownNow()
    }

    @Test fun `retry delay grows and stays capped`() {
        assertEquals(listOf(1_000L, 2_000L, 4_000L, 8_000L, 15_000L, 15_000L), (1..6).map(OutboxRunner::retryDelayMs))
    }
}
