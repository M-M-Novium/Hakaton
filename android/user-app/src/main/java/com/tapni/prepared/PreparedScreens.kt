package com.tapni.prepared

import androidx.activity.compose.BackHandler
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.material3.Button
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.DisposableEffect
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.platform.LocalLifecycleOwner
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp
import androidx.lifecycle.Lifecycle
import androidx.lifecycle.LifecycleEventObserver
import com.tapni.nfc.NfcAvailability
import com.tapni.user.SuccessChime
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.NonCancellable
import kotlinx.coroutines.delay
import kotlinx.coroutines.isActive
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext
import java.util.UUID

/**
 * "Prisloni telefon": offers exactly this response while the screen is visible (started) and withdraws it when the
 * screen closes or the app goes to the background. Leaving without a hand-over deletes the response: there is no list
 * to come back to, the user scans the QR code again.
 */
@Composable
fun HandOverScreen(submissionId: UUID, onDone: () -> Unit) {
    val context = LocalContext.current
    val handOver = remember { PreparedServices.handOver(context) }
    val state by handOver.state.collectAsState()
    val lifecycleOwner = LocalLifecycleOwner.current
    val scope = rememberCoroutineScope()
    var response: PreparedResponse? by remember { mutableStateOf(null) }
    var missing by remember { mutableStateOf(false) }
    var nfcStatus by remember { mutableStateOf("") }

    LaunchedEffect(Unit) {
        while (true) {
            nfcStatus = NfcAvailability.from(context).message
            delay(1_000)
        }
    }
    DisposableEffect(lifecycleOwner, submissionId) {
        val observer = LifecycleEventObserver { _, event ->
            when (event) {
                Lifecycle.Event.ON_START -> scope.launch {
                    if (handOver.state.value == HandOverState.Delivered(submissionId)) return@launch
                    response = withContext(Dispatchers.IO) { PreparedServices.responses(context).get(submissionId) }
                    try {
                        missing = !withContext(Dispatchers.IO + NonCancellable) { handOver.open(submissionId) }
                    } finally {
                        // The screen may have closed or gone to the background while the offer was being opened.
                        if (!isActive || !lifecycleOwner.lifecycle.currentState.isAtLeast(Lifecycle.State.STARTED)) handOver.close()
                    }
                }
                Lifecycle.Event.ON_STOP -> handOver.close()
                else -> Unit
            }
        }
        lifecycleOwner.lifecycle.addObserver(observer)
        onDispose {
            lifecycleOwner.lifecycle.removeObserver(observer)
            handOver.close()
        }
    }

    val delivered = state == HandOverState.Delivered(submissionId)
    val finish: () -> Unit = {
        scope.launch {
            withContext(Dispatchers.IO + NonCancellable) { handOver.delete(submissionId) }
            handOver.dismiss()
            onDone()
        }
    }
    BackHandler(onBack = finish)
    LaunchedEffect(delivered) {
        if (delivered) SuccessChime.play()
    }

    Column(
        modifier = Modifier.fillMaxSize(),
        verticalArrangement = Arrangement.spacedBy(24.dp, Alignment.CenterVertically),
        horizontalAlignment = Alignment.CenterHorizontally,
    ) {
        when {
            delivered -> {
                Text("Predato terminalu", style = MaterialTheme.typography.headlineMedium, textAlign = TextAlign.Center)
                Text("Ishod provere saopštava radnik na šalteru.", textAlign = TextAlign.Center)
                Button(onClick = finish, modifier = Modifier.fillMaxWidth()) { Text("Gotovo") }
            }
            missing -> {
                Text("Ovaj odgovor više nije pripremljen.", textAlign = TextAlign.Center)
                Button(onClick = finish, modifier = Modifier.fillMaxWidth()) { Text("Nazad") }
            }
            else -> {
                Text("Prislonite telefon na terminal", style = MaterialTheme.typography.headlineMedium, textAlign = TextAlign.Center)
                response?.let { Text("${it.processName}\n${it.institutionName}", textAlign = TextAlign.Center) }
                Text(
                    "Telefon mora biti otključan. Držite ga uz terminal dok terminal ne pokaže ishod.",
                    textAlign = TextAlign.Center,
                    style = MaterialTheme.typography.bodyMedium,
                )
                Text(nfcStatus, textAlign = TextAlign.Center, style = MaterialTheme.typography.bodySmall)
                OutlinedButton(onClick = finish, modifier = Modifier.fillMaxWidth()) { Text("Odustani") }
            }
        }
    }
}
