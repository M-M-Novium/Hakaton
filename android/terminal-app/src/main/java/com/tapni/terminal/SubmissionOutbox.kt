package com.tapni.terminal

import java.io.File
import java.io.FileOutputStream
import java.io.IOException
import java.util.UUID
import java.util.concurrent.ScheduledExecutorService
import java.util.concurrent.ScheduledFuture
import java.util.concurrent.TimeUnit

data class PendingSubmission(val submissionId: UUID, val json: String)

/** Read submissions waiting for the server's verdict. They survive an app restart and are deleted after it. */
interface PendingSubmissionStore {
    fun save(submissionId: UUID, json: String)
    fun all(): List<PendingSubmission>
    fun delete(submissionId: UUID)
}

/**
 * One file per submission in the app's no-backup directory, written atomically so the terminal can tell the
 * phone "stored" only once the bytes are on disk. File names sort in the order the submissions were read.
 */
class FilePendingSubmissionStore(private val directory: File) : PendingSubmissionStore {
    @Synchronized override fun save(submissionId: UUID, json: String) {
        // The phone never changes a response under the same submission_id, so a second read is already stored.
        if (fileOf(submissionId) != null) return
        directory.mkdirs()
        val sequence = maxOf(System.currentTimeMillis(), (files().lastOrNull()?.let(::sequenceOf) ?: 0L) + 1)
        val target = File(directory, "%013d-%s.json".format(sequence, submissionId))
        val temporary = File(directory, "${target.name}.tmp")
        FileOutputStream(temporary).use { output ->
            output.write(json.toByteArray(Charsets.UTF_8))
            output.fd.sync()
        }
        // rename(2) is atomic within one directory; java.nio.file.Files needs API 26 and minSdk is 24.
        if (!temporary.renameTo(target)) {
            temporary.delete()
            throw IOException("Could not store submission")
        }
    }

    @Synchronized override fun all(): List<PendingSubmission> =
        files().map { PendingSubmission(idOf(it), it.readText(Charsets.UTF_8)) }

    @Synchronized override fun delete(submissionId: UUID) {
        fileOf(submissionId)?.delete()
    }

    private fun files(): List<File> =
        directory.listFiles { file -> file.isFile && file.name.endsWith(".json") }.orEmpty().sortedBy { it.name }

    private fun fileOf(submissionId: UUID): File? = files().firstOrNull { idOf(it) == submissionId }

    private fun idOf(file: File): UUID = UUID.fromString(file.name.removeSuffix(".json").substringAfter('-'))

    private fun sequenceOf(file: File): Long = file.name.substringBefore('-').toLong()
}

data class Delivery(val submissionId: UUID, val result: SendResult)

/** What one pass over the outbox did; [stoppedBy] is why it stopped early, if it did. */
data class FlushResult(val delivered: List<Delivery>, val stoppedBy: SendResult?) {
    val isDrained: Boolean get() = stoppedBy == null
}

/**
 * Keeps every submission read from a phone until the server gives a verdict (contracts/terminal-api.md, "Pravila").
 * Sending again is safe because the server accepts a repeated `submission_id` as a duplicate.
 */
class SubmissionOutbox(
    private val store: PendingSubmissionStore,
    private val client: SubmissionClient,
    private val settings: () -> TerminalSettings?,
) {
    /** Called by the NFC reader before it acknowledges the phone; returns once the submission is on disk. */
    fun accept(submissionId: UUID, json: String): Boolean {
        store.save(submissionId, json)
        return true
    }

    fun pendingCount(): Int = store.all().size

    /** Sends pending submissions in order and stops at the first one the server could not judge. */
    @Synchronized fun flush(): FlushResult {
        val delivered = mutableListOf<Delivery>()
        for (pending in store.all()) {
            val current = settings() ?: return FlushResult(delivered, SendResult.NotConfigured)
            when (val result = client.send(current, pending.json)) {
                is SendResult.Accepted, is SendResult.Rejected -> {
                    store.delete(pending.submissionId)
                    delivered += Delivery(pending.submissionId, result)
                }
                SendResult.NotConfigured, SendResult.Unavailable -> return FlushResult(delivered, result)
            }
        }
        return FlushResult(delivered, stoppedBy = null)
    }
}

/** Runs [SubmissionOutbox.flush] on [executor] and retries with a growing delay while the server is unreachable. */
class OutboxRunner(
    private val outbox: SubmissionOutbox,
    private val executor: ScheduledExecutorService,
    private val onFlushed: (FlushResult) -> Unit,
) {
    private var attempt = 0
    private var run = 0
    private var retry: ScheduledFuture<*>? = null

    /** Send now: after a read, at start-up, or after the settings changed. */
    @Synchronized fun kick() {
        retry?.cancel(false)
        attempt = 0
        val current = ++run
        executor.execute { runOnce(current) }
    }

    private fun runOnce(current: Int) {
        val result = outbox.flush()
        onFlushed(result)
        if (result.isDrained) return
        synchronized(this) {
            // A kick() during this flush started a newer chain; only that one keeps retrying.
            if (current != run) return
            attempt++
            retry = executor.schedule({ runOnce(current) }, retryDelayMs(attempt), TimeUnit.MILLISECONDS)
        }
    }

    companion object {
        private const val maxRetryDelayMs = 15_000L

        fun retryDelayMs(attempt: Int): Long = minOf(maxRetryDelayMs, 1_000L shl (attempt - 1).coerceIn(0, 4))
    }
}
