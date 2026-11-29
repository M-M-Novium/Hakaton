package com.tapni.storage

import android.content.Context
import android.security.keystore.KeyGenParameterSpec
import android.security.keystore.KeyProperties
import android.util.AtomicFile
import java.io.File
import java.security.KeyStore
import java.security.SecureRandom
import javax.crypto.Cipher
import javax.crypto.KeyGenerator
import javax.crypto.SecretKey
import javax.crypto.spec.GCMParameterSpec

internal interface ProtectedBytesStore {
    fun read(): ByteArray?
    fun write(bytes: ByteArray)
}

internal interface ByteProtector {
    fun seal(bytes: ByteArray): ByteArray
    fun open(bytes: ByteArray): ByteArray
}

/** The SQLCipher passphrase is generated once; only its Keystore-wrapped form is persisted. */
internal class PassphraseVault(
    private val store: ProtectedBytesStore,
    private val protector: ByteProtector,
    private val databaseExists: () -> Boolean,
    private val randomBytes: () -> ByteArray
) {
    @Synchronized fun getOrCreate(): ByteArray {
        store.read()?.let { return protector.open(it).also { key -> require(key.size == 32) } }
        check(!databaseExists()) { "Database key is missing for an existing database" }
        val key = randomBytes()
        require(key.size == 32)
        store.write(protector.seal(key))
        return key
    }
}

internal class AndroidDatabaseKeyVault(context: Context) {
    private val appContext = context.applicationContext
    private val keyFile = File(appContext.noBackupFilesDir, "tapni-database-key.bin")
    private val atomicFile = AtomicFile(keyFile)

    private val vault = PassphraseVault(
        store = object : ProtectedBytesStore {
            override fun read(): ByteArray? =
                if (keyFile.exists()) atomicFile.openRead().use { it.readBytes() } else null

            override fun write(bytes: ByteArray) {
                val output = atomicFile.startWrite()
                try {
                    output.write(bytes)
                    atomicFile.finishWrite(output)
                } catch (error: Exception) {
                    atomicFile.failWrite(output)
                    throw error
                }
            }
        },
        protector = AndroidKeystoreAesBox(),
        databaseExists = { appContext.getDatabasePath(DatabaseProvider.NAME).exists() },
        randomBytes = { ByteArray(32).also { SecureRandom().nextBytes(it) } }
    )

    fun getOrCreate(): ByteArray = vault.getOrCreate()
}

private class AndroidKeystoreAesBox : ByteProtector {
    private val alias = "tapni_database_wrapping_key_v1"

    private fun keyStore(): KeyStore = KeyStore.getInstance("AndroidKeyStore").apply { load(null) }

    private fun existingKey(): SecretKey =
        (keyStore().getEntry(alias, null) as? KeyStore.SecretKeyEntry)?.secretKey
            ?: throw IllegalStateException("Database wrapping key is missing")

    private fun createOrGetKey(): SecretKey {
        (keyStore().getEntry(alias, null) as? KeyStore.SecretKeyEntry)?.let { return it.secretKey }
        val generator = KeyGenerator.getInstance(KeyProperties.KEY_ALGORITHM_AES, "AndroidKeyStore")
        generator.init(
            KeyGenParameterSpec.Builder(
                alias,
                KeyProperties.PURPOSE_ENCRYPT or KeyProperties.PURPOSE_DECRYPT
            ).setBlockModes(KeyProperties.BLOCK_MODE_GCM)
                .setEncryptionPaddings(KeyProperties.ENCRYPTION_PADDING_NONE)
                .setKeySize(256)
                .build()
        )
        return generator.generateKey()
    }

    override fun seal(bytes: ByteArray): ByteArray {
        val cipher = Cipher.getInstance("AES/GCM/NoPadding")
        cipher.init(Cipher.ENCRYPT_MODE, createOrGetKey())
        val iv = cipher.iv
        require(iv.size == 12)
        return byteArrayOf(1, iv.size.toByte()) + iv + cipher.doFinal(bytes)
    }

    override fun open(bytes: ByteArray): ByteArray {
        require(bytes.size >= 2 + 12 + 16 && bytes[0].toInt() == 1) { "Invalid database key envelope" }
        val ivSize = bytes[1].toInt() and 0xff
        require(ivSize == 12 && bytes.size >= 2 + ivSize + 16) { "Invalid database key envelope" }
        val iv = bytes.copyOfRange(2, 2 + ivSize)
        val cipher = Cipher.getInstance("AES/GCM/NoPadding")
        cipher.init(Cipher.DECRYPT_MODE, existingKey(), GCMParameterSpec(128, iv))
        return cipher.doFinal(bytes.copyOfRange(2 + ivSize, bytes.size))
    }
}
