package com.tapni.prepared

import android.content.Context
import android.content.pm.ApplicationInfo
import androidx.activity.compose.BackHandler
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.Button
import androidx.compose.material3.Card
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.DisposableEffect
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.platform.LocalLifecycleOwner
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp
import androidx.lifecycle.Lifecycle
import androidx.lifecycle.LifecycleEventObserver
import com.tapni.nfc.NfcAvailability
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.NonCancellable
import kotlinx.coroutines.isActive
import kotlinx.coroutines.delay
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext
import org.json.JSONObject
import java.text.DateFormat
import java.util.Date
import java.util.UUID

/** "Pripremljeno": the list, or the hand-over screen for the response the user chose. */
@Composable
fun PreparedScreen(openFirst: UUID? = null) {
    var handingOver: String? by rememberSaveable { mutableStateOf(openFirst?.toString()) }
    val chosen = handingOver
    if (chosen == null) {
        PreparedList(onHandOver = { handingOver = it.toString() })
    } else {
        HandOverScreen(UUID.fromString(chosen), onDone = { handingOver = null })
    }
}

@Composable
private fun PreparedList(onHandOver: (UUID) -> Unit) {
    val context = LocalContext.current
    val scope = rememberCoroutineScope()
    var items: List<PreparedResponse>? by remember { mutableStateOf(null) }
    var reload by remember { mutableIntStateOf(0) }
    var confirmDelete: PreparedResponse? by remember { mutableStateOf(null) }

    LaunchedEffect(reload) {
        items = withContext(Dispatchers.IO) { PreparedServices.responses(context).list() }
    }

    LazyColumn(modifier = Modifier.fillMaxSize(), verticalArrangement = Arrangement.spacedBy(12.dp)) {
        val current = items
        when {
            current == null -> item { Text("Učitavanje…") }
            current.isEmpty() -> item {
                Text("Nema pripremljenih odgovora. Skenirajte QR kod procesa i potvrdite odgovor da biste ga ovde predali terminalu.")
            }
            else -> items(current, key = { it.submissionId }) { response ->
                PreparedCard(response, onHandOver = { onHandOver(response.submissionId) }, onDelete = { confirmDelete = response })
            }
        }
        if (isDebuggable(context)) {
            item {
                ProbeCreator(onCreate = { processId ->
                    scope.launch {
                        withContext(Dispatchers.IO) { PreparedServices.responses(context).addProbe(processId) }
                        reload++
                    }
                })
            }
        }
    }

    confirmDelete?.let { response ->
        AlertDialog(
            onDismissRequest = { confirmDelete = null },
            title = { Text("Obrisati odgovor?") },
            text = { Text("Pripremljen odgovor za „${response.processName}“ biće obrisan sa telefona.") },
            confirmButton = {
                TextButton(onClick = {
                    confirmDelete = null
                    scope.launch {
                        withContext(Dispatchers.IO) { PreparedServices.handOver(context).delete(response.submissionId) }
                        reload++
                    }
                }) { Text("Obriši") }
            },
            dismissButton = { TextButton(onClick = { confirmDelete = null }) { Text("Odustani") } },
        )
    }
}

@Composable
private fun PreparedCard(response: PreparedResponse, onHandOver: () -> Unit, onDelete: () -> Unit) {
    Card(modifier = Modifier.fillMaxWidth()) {
        Column(modifier = Modifier.padding(16.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
            Text(response.processName, style = MaterialTheme.typography.titleMedium)
            Text(response.institutionName, style = MaterialTheme.typography.bodyMedium)
            Text(
                "Pripremljeno ${DateFormat.getDateTimeInstance(DateFormat.MEDIUM, DateFormat.SHORT).format(Date(response.createdAtMillis))}",
                style = MaterialTheme.typography.bodySmall,
            )
            Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                Button(onClick = onHandOver) { Text("Prisloni telefon") }
                OutlinedButton(onClick = onDelete) { Text("Obriši") }
            }
        }
    }
}

/**
 * "Prisloni telefon": offers exactly this response while the screen is visible (started) and withdraws it when the
 * screen closes or the app goes to the background.
 */
@Composable
private fun HandOverScreen(submissionId: UUID, onDone: () -> Unit) {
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

    val finish = {
        handOver.dismiss()
        onDone()
    }
    BackHandler(onBack = finish)

    Column(
        modifier = Modifier.fillMaxSize(),
        verticalArrangement = Arrangement.spacedBy(24.dp, androidx.compose.ui.Alignment.CenterVertically),
        horizontalAlignment = androidx.compose.ui.Alignment.CenterHorizontally,
    ) {
        val delivered = state == HandOverState.Delivered(submissionId)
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

/** Debug builds only: a made-up prepared response until scanning and filling (mvp-flow-a 8.1–8.3) exist. */
@Composable
private fun ProbeCreator(onCreate: (String) -> Unit) {
    var processId by rememberSaveable { mutableStateOf("") }
    Card(modifier = Modifier.fillMaxWidth()) {
        Column(modifier = Modifier.padding(16.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
            Text("Proba (samo debug)", style = MaterialTheme.typography.titleSmall)
            Text(
                "Izmišljen odgovor iz contracts/examples/submission.json. Uz ID procesa iz WebApp-a server ga verifikuje; bez njega odgovara da proces ne postoji.",
                style = MaterialTheme.typography.bodySmall,
            )
            OutlinedTextField(
                value = processId,
                onValueChange = { processId = it.trim() },
                label = { Text("ID procesa (nije obavezno)") },
                singleLine = true,
                modifier = Modifier.fillMaxWidth(),
            )
            OutlinedButton(onClick = { onCreate(processId) }) { Text("Dodaj probni odgovor") }
        }
    }
}

private fun isDebuggable(context: Context) = context.applicationInfo.flags and ApplicationInfo.FLAG_DEBUGGABLE != 0

private const val EXAMPLE_PROCESS_ID = "0193f2a4-8a00-7c10-9e00-112233445566"

private fun PreparedResponses.addProbe(processId: String) {
    val id = UUID.randomUUID()
    val process = processId.ifBlank { EXAMPLE_PROCESS_ID }
    val payload = JSONObject()
        .put("v", 1)
        .put("submission_id", id.toString())
        .put("process_id", process)
        .put(
            "values",
            JSONObject()
                .put("personal.first_name", "Đorđe")
                .put("personal.last_name", "Šćepanović")
                .put("personal.jmbg", "9999999999999")
                .put("personal.date_of_birth", "2002-05-15")
                .put("contact.email", "djordje.simulacija@example.com"),
        )
        .toString()
    add(PreparedResponse(id, process, "Simulacija", "Probni odgovor", payload, "[]", System.currentTimeMillis()))
}
