package com.tapni.terminal

import androidx.test.ext.junit.runners.AndroidJUnit4
import androidx.test.platform.app.InstrumentationRegistry
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Test
import org.junit.runner.RunWith
import java.security.KeyStore
import java.util.UUID

@RunWith(AndroidJUnit4::class)
class TerminalSettingsStoreTest {
    @Test fun encryptedFileDoesNotExposeDeskKeyAndReopensWithKeystoreKey() {
        val context = InstrumentationRegistry.getInstrumentation().targetContext
        val suffix = UUID.randomUUID().toString()
        val alias = "tapni_terminal_settings_test_$suffix"
        val store = TerminalSettingsStore(context, "terminal-settings-test-$suffix.bin", alias)
        val settings = TerminalSettings("https://example.com", "secret-$suffix")
        try {
            store.save(settings)
            val raw = store.encryptedFile().readBytes().toString(Charsets.ISO_8859_1)
            assertFalse(raw.contains(settings.deskKey))
            assertFalse(raw.contains(settings.serverUrl))
            assertEquals(
                settings,
                TerminalSettingsStore(context, "terminal-settings-test-$suffix.bin", alias).load()
            )
        } finally {
            store.encryptedFile().delete()
            KeyStore.getInstance("AndroidKeyStore").apply { load(null) }.deleteEntry(alias)
        }
    }
}
