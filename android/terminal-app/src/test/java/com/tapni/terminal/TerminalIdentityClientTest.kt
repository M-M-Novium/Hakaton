package com.tapni.terminal

import org.junit.Assert.assertEquals
import org.junit.Assert.assertThrows
import org.junit.Assert.assertTrue
import org.junit.Test
import java.net.InetAddress
import java.net.ServerSocket
import java.util.concurrent.atomic.AtomicReference
import java.util.concurrent.TimeUnit
import kotlin.concurrent.thread

class TerminalIdentityClientTest {
    private fun withServer(status: Int, body: String, block: (String, () -> String?) -> Unit) {
        ServerSocket(0, 1, InetAddress.getByName("127.0.0.1")).use { server ->
            server.soTimeout = 5_000
            val receivedKey = AtomicReference<String?>()
            val serverThread = thread {
                server.accept().use { socket ->
                    val reader = socket.getInputStream().bufferedReader()
                    val requestLine = reader.readLine()
                    assertEquals("GET /api/terminal/me HTTP/1.1", requestLine)
                    while (true) {
                        val line = reader.readLine()
                        if (line.isNullOrEmpty()) break
                        if (line.startsWith("X-Desk-Key:", ignoreCase = true)) {
                            receivedKey.set(line.substringAfter(':').trim())
                        }
                    }
                    val bytes = body.toByteArray(Charsets.UTF_8)
                    socket.getOutputStream().apply {
                        write("HTTP/1.1 $status Test\r\nContent-Length: ${bytes.size}\r\nConnection: close\r\n\r\n".toByteArray())
                        write(bytes)
                        flush()
                    }
                }
            }
            try {
                block("http://127.0.0.1:${server.localPort}") { receivedKey.get() }
            } finally {
                serverThread.join(5_000)
            }
        }
    }

    @Test fun correctKeyReturnsDeskAndInstitution() = withServer(
        200,
        """{"desk":{"name":"Šalter 1"},"institution":{"name":"Demo ustanova"}}"""
    ) { url, receivedKey ->
        val result = TerminalIdentityClient().check(TerminalSettings(url, "demo-secret"))
        assertEquals(IdentityResult.Verified("Šalter 1", "Demo ustanova"), result)
        assertEquals("demo-secret", receivedKey())
    }

    @Test fun wrongKeyIsReportedWithoutEchoingIt() = withServer(401, "{}") { url, _ ->
        val result = TerminalIdentityClient().check(TerminalSettings(url, "wrong-secret"))
        assertEquals(IdentityResult.InvalidKey, result)
    }

    @Test fun unavailableServerReturnsWithinTheCallDeadline() {
        val url = ServerSocket(0, 1, InetAddress.getByName("127.0.0.1")).use {
            "http://127.0.0.1:${it.localPort}"
        }
        val started = System.nanoTime()
        assertEquals(IdentityResult.Unavailable, TerminalIdentityClient().check(TerminalSettings(url, "demo")))
        assertTrue(TimeUnit.NANOSECONDS.toSeconds(System.nanoTime() - started) < 10)
    }

    @Test fun baseUrlRejectsExtraPathAndInvalidScheme() {
        assertThrows(IllegalArgumentException::class.java) {
            TerminalIdentityClient.normalizeServerUrl("ftp://example.com")
        }
        assertThrows(IllegalArgumentException::class.java) {
            TerminalIdentityClient.normalizeServerUrl("https://example.com/api")
        }
    }
}
