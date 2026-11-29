package com.tapni.terminal

import android.content.Context
import android.security.keystore.KeyGenParameterSpec
import android.security.keystore.KeyProperties
import android.util.AtomicFile
import org.json.JSONObject
import java.io.File
import java.security.KeyStore
import javax.crypto.Cipher
import javax.crypto.KeyGenerator
import javax.crypto.SecretKey
import javax.crypto.spec.GCMParameterSpec

/** Stores both settings encrypted; the AES wrapping key never leaves Android Keystore. */
internal class TerminalSettingsStore(
    context: Context,
    fileName: String = "terminal-settings.bin",
    private val alias: String = "tapni_terminal_settings_v1"
) {
    private val file = AtomicFile(File(context.applicationContext.noBackupFilesDir, fileName))

    @Synchronized fun load(): TerminalSettings? {
        if (!file.baseFile.exists()) return null
        val bytes = file.openRead().use { it.readBytes() }
        require(bytes.size >= 2 + 12 + 16 && bytes[0].toInt() == 1) { "Invalid settings envelope" }
        val ivLength = bytes[1].toInt() and 0xff
        require(ivLength == 12 && bytes.size >= 2 + ivLength + 16) { "Invalid settings envelope" }
        val cipher = Cipher.getInstance("AES/GCM/NoPadding")
        cipher.init(
            Cipher.DECRYPT_MODE,
            existingKey(),
            GCMParameterSpec(128, bytes.copyOfRange(2, 2 + ivLength))
        )
        val plaintext = cipher.doFinal(bytes.copyOfRange(2 + ivLength, bytes.size))
        return try {
            val json = JSONObject(plaintext.toString(Charsets.UTF_8))
            TerminalSettings(json.getString("server_url"), json.getString("desk_key"))
        } finally {
            plaintext.fill(0)
        }
    }

    @Synchronized fun save(settings: TerminalSettings) {
        require(settings.deskKey.isNotBlank()) { "Unesi ključ šaltera" }
        val base = TerminalIdentityClient.normalizeServerUrl(settings.serverUrl)
        val plaintext = JSONObject()
            .put("server_url", base)
            .put("desk_key", settings.deskKey)
            .toString()
            .toByteArray(Charsets.UTF_8)
        val cipher = Cipher.getInstance("AES/GCM/NoPadding")
        val encrypted = try {
            cipher.init(Cipher.ENCRYPT_MODE, createOrGetKey())
            byteArrayOf(1, cipher.iv.size.toByte()) + cipher.iv + cipher.doFinal(plaintext)
        } finally {
            plaintext.fill(0)
        }
        val output = file.startWrite()
        try {
            output.write(encrypted)
            file.finishWrite(output)
        } catch (error: Exception) {
            file.failWrite(output)
            throw error
        }
    }

    internal fun encryptedFile(): File = file.baseFile

    private fun keyStore(): KeyStore = KeyStore.getInstance("AndroidKeyStore").apply { load(null) }

    private fun existingKey(): SecretKey =
        (keyStore().getEntry(alias, null) as? KeyStore.SecretKeyEntry)?.secretKey
            ?: throw IllegalStateException("Terminal settings key is missing")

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
}
