package com.tapni.storage

import org.junit.Assert.assertArrayEquals
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertThrows
import org.junit.Test

class PassphraseVaultTest {
    private class MemoryStore : ProtectedBytesStore {
        var blob: ByteArray? = null
        override fun read(): ByteArray? = blob?.copyOf()
        override fun write(bytes: ByteArray) { blob = bytes.copyOf() }
    }

    private val protector = object : ByteProtector {
        override fun seal(bytes: ByteArray): ByteArray = bytes.map { (it.toInt() xor 0x55).toByte() }.toByteArray()
        override fun open(bytes: ByteArray): ByteArray = seal(bytes)
    }

    @Test fun generatesOnceAndReusesTheSamePassphraseAfterReopen() {
        val stored = MemoryStore()
        var generationCount = 0
        val generator = {
            generationCount++
            ByteArray(32) { it.toByte() }
        }
        val first = PassphraseVault(stored, protector, { false }, generator).getOrCreate()
        val reopened = PassphraseVault(stored, protector, { true }, generator).getOrCreate()

        assertArrayEquals(first, reopened)
        assertEquals(1, generationCount)
        assertFalse(first.contentEquals(stored.blob))
    }

    @Test fun neverReplacesMissingKeyForExistingDatabase() {
        val vault = PassphraseVault(MemoryStore(), protector, { true }, { ByteArray(32) })
        assertThrows(IllegalStateException::class.java) { vault.getOrCreate() }
    }
}
