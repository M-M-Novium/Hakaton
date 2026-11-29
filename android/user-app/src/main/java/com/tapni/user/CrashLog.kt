package com.tapni.user

import android.content.Context
import android.content.pm.ApplicationInfo
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.text.selection.SelectionContainer
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalContext
import java.io.File

/**
 * Debug builds only: keeps the stack trace of the last crash and shows it on the next start, so a crash on a phone
 * without USB debugging can still be read. The trace holds class and method names, not profile values.
 */
object CrashLog {
    private fun file(context: Context) = File(context.filesDir, "last-crash.txt")

    private fun isDebuggable(context: Context) = context.applicationInfo.flags and ApplicationInfo.FLAG_DEBUGGABLE != 0

    fun install(context: Context) {
        if (!isDebuggable(context)) return
        val appContext = context.applicationContext
        val previous = Thread.getDefaultUncaughtExceptionHandler()
        Thread.setDefaultUncaughtExceptionHandler { thread, error ->
            runCatching { file(appContext).writeText(error.stackTraceToString().take(8_000)) }
            previous?.uncaughtException(thread, error)
        }
    }

    fun read(context: Context): String? = file(context).takeIf { isDebuggable(context) && it.exists() }?.readText()

    fun clear(context: Context) {
        file(context).delete()
    }
}

@Composable
fun LastCrashDialog() {
    val context = LocalContext.current
    var trace by remember { mutableStateOf(CrashLog.read(context)) }
    val current = trace ?: return
    AlertDialog(
        onDismissRequest = {},
        title = { Text("Aplikacija je pala prošli put") },
        text = {
            SelectionContainer(Modifier.verticalScroll(rememberScrollState())) {
                Text(current, style = MaterialTheme.typography.bodySmall)
            }
        },
        confirmButton = {
            TextButton(onClick = {
                CrashLog.clear(context)
                trace = null
            }) { Text("U redu") }
        },
    )
}
