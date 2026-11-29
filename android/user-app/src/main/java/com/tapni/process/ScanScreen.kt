package com.tapni.process

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.material3.Button
import androidx.compose.material3.Card
import androidx.compose.material3.CardDefaults
import androidx.compose.material3.Checkbox
import androidx.compose.material3.CircularProgressIndicator
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateMapOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import com.journeyapps.barcodescanner.ScanContract
import com.journeyapps.barcodescanner.ScanOptions
import androidx.activity.compose.BackHandler
import androidx.activity.compose.rememberLauncherForActivityResult
import com.tapni.prepared.PreparedResponse
import com.tapni.prepared.PreparedServices
import com.tapni.profile.FieldDraft
import com.tapni.profile.FieldInput
import com.tapni.profile.FieldRules
import com.tapni.profile.FieldSpec
import com.tapni.profile.FieldValue
import com.tapni.profile.ProfileServices
import com.tapni.profile.Reason
import com.tapni.profile.displayValue
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext
import java.util.UUID

private sealed interface ScanStep {
    data object Start : ScanStep
    data class Loading(val link: ProcessLink) : ScanStep
    data class Problem(val message: String, val retry: ProcessLink?) : ScanStep
    data class Fill(val form: ProcessForm, val profile: Map<String, FieldValue>) : ScanStep
}

/** "Skeniraj" (mvp-flow-a 8.1–8.3): QR code → process fields → filled from the profile → confirmed response. */
@Composable
fun ScanScreen(onPrepared: (UUID) -> Unit) {
    val context = LocalContext.current
    var step: ScanStep by remember { mutableStateOf(ScanStep.Start) }

    fun open(text: String) {
        step = ProcessQr.parse(text)?.let(ScanStep::Loading)
            ?: ScanStep.Problem("Ovo nije QR kod TapNi procesa. Skenirajte kod sa šaltera ili sajta ustanove.", retry = null)
    }

    when (val current = step) {
        ScanStep.Start -> StartScan(onCode = ::open)
        is ScanStep.Loading -> {
            LaunchedEffect(current.link) {
                step = withContext(Dispatchers.IO) {
                    when (val result = ProcessFetcher.fetch(current.link)) {
                        is FetchResult.Loaded -> {
                            val profile = ProfileServices.profile(context)
                            val catalog = profile.catalogSpecs()
                            ScanStep.Fill(ProcessForm(result.process, catalog), profile.all())
                        }
                        FetchResult.NotFound -> ScanStep.Problem("Ovaj proces više ne postoji. Pitajte na šalteru za novi QR kod.", retry = null)
                        FetchResult.Unavailable -> ScanStep.Problem("Server ustanove nije dostupan. Proverite da li je telefon na mreži.", retry = current.link)
                    }
                }
            }
            Column(Modifier.fillMaxSize(), verticalArrangement = Arrangement.Center, horizontalAlignment = Alignment.CenterHorizontally) {
                CircularProgressIndicator()
                Text("Preuzimam polja procesa…", modifier = Modifier.padding(top = 16.dp))
            }
        }
        is ScanStep.Problem -> Column(verticalArrangement = Arrangement.spacedBy(16.dp)) {
            Text(current.message)
            current.retry?.let { link -> Button(onClick = { step = ScanStep.Loading(link) }) { Text("Pokušaj ponovo") } }
            OutlinedButton(onClick = { step = ScanStep.Start }) { Text("Nazad") }
        }
        is ScanStep.Fill -> FillAndConfirm(current.form, current.profile, onCancel = { step = ScanStep.Start }, onPrepared = onPrepared)
    }
}

@Composable
private fun StartScan(onCode: (String) -> Unit) {
    var pasted by remember { mutableStateOf("") }
    val scanner = rememberLauncherForActivityResult(ScanContract()) { result -> result.contents?.let(onCode) }
    Column(verticalArrangement = Arrangement.spacedBy(16.dp)) {
        Text("Skenirajte QR kod usluge sa šaltera ili sajta ustanove. Aplikacija preuzima samo listu polja; vaši podaci ne napuštaju telefon dok ih ne predate terminalu.")
        Button(
            onClick = {
                scanner.launch(
                    ScanOptions()
                        .setDesiredBarcodeFormats(ScanOptions.QR_CODE)
                        .setPrompt("Usmerite kameru na QR kod procesa")
                        .setBeepEnabled(false)
                        .setOrientationLocked(false),
                )
            },
            modifier = Modifier.fillMaxWidth(),
        ) { Text("Skeniraj QR kod") }
        Text(
            "Kamera se koristi samo za čitanje QR koda; Android će prvi put tražiti dozvolu.",
            style = MaterialTheme.typography.bodySmall,
        )
        HorizontalDivider()
        OutlinedTextField(
            value = pasted,
            onValueChange = { pasted = it },
            label = { Text("ili nalepite tekst koda (tapni://process…)") },
            modifier = Modifier.fillMaxWidth(),
        )
        OutlinedButton(onClick = { onCode(pasted) }, enabled = pasted.isNotBlank()) { Text("Otvori") }
    }
}

@Composable
private fun FillAndConfirm(form: ProcessForm, profile: Map<String, FieldValue>, onCancel: () -> Unit, onPrepared: (UUID) -> Unit) {
    val context = LocalContext.current
    val scope = rememberCoroutineScope()
    val drafts = remember(form) { mutableStateMapOf<String, FieldDraft>().apply { putAll(form.initialDrafts(profile)) } }
    var problems: Map<String, Reason> by remember(form) { mutableStateOf(emptyMap()) }
    var confirming: Map<String, FieldValue>? by remember(form) { mutableStateOf(null) }
    var saveChanges by remember(form) { mutableStateOf(true) }
    var saving by remember { mutableStateOf(false) }
    val fromProfile = remember(form) { form.fields.filter { profile.containsKey(it.key) && drafts[it.key] != null }.map { it.key }.toSet() }

    val values = confirming
    if (values == null) {
        BackHandler(onBack = onCancel)
        LazyColumn(verticalArrangement = Arrangement.spacedBy(12.dp)) {
            item { ProcessHeader(form) }
            item {
                val missing = form.fields.count { it.required && form.evaluate(drafts).second[it.key] == Reason.Required }
                Text(
                    if (missing == 0) "Svi obavezni podaci su popunjeni iz profila. Proverite ih." else "Dopunite $missing obaveznih podataka koji nisu u profilu.",
                    style = MaterialTheme.typography.bodyMedium,
                )
            }
            items(form.fields, key = { it.key }) { field ->
                FieldCard(
                    field = field,
                    draft = drafts[field.key],
                    supported = form.isSupported(field),
                    fromProfile = field.key in fromProfile,
                    missing = field.required && form.evaluate(mapOf(field.key to (drafts[field.key] ?: return@items))).second[field.key] == Reason.Required,
                    problem = problems[field.key],
                    onDraftChange = { drafts[field.key] = it; problems = problems - field.key },
                )
            }
            item {
                Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                    OutlinedButton(onClick = onCancel) { Text("Odustani") }
                    Button(onClick = {
                        val (checked, found) = form.evaluate(drafts)
                        problems = found
                        if (found.isEmpty()) confirming = checked
                    }) { Text("Pregledaj i potvrdi") }
                }
            }
        }
    } else {
        BackHandler { confirming = null }
        val changes = remember(values) { form.profileChanges(values, profile) }
        LazyColumn(verticalArrangement = Arrangement.spacedBy(8.dp)) {
            item { ProcessHeader(form) }
            item { Text("Ovo će biti predato terminalu na šalteru:", fontWeight = FontWeight.SemiBold) }
            items(form.fields.filter { values.containsKey(it.key) }, key = { it.key }) { field ->
                Column(Modifier.padding(vertical = 4.dp)) {
                    Text(field.label, style = MaterialTheme.typography.bodySmall)
                    Text(displayValue(field, values.getValue(field.key)), style = MaterialTheme.typography.bodyLarge)
                }
            }
            if (changes.fresh.isNotEmpty()) {
                item { Text("Novi podaci (${changes.fresh.size}) biće sačuvani u profil za sledeći put.", style = MaterialTheme.typography.bodySmall) }
            }
            if (changes.changed.isNotEmpty()) {
                item {
                    val labels = form.fields.filter { it.key in changes.changed }.joinToString(", ") { it.label }
                    Row(verticalAlignment = Alignment.CenterVertically) {
                        Checkbox(checked = saveChanges, onCheckedChange = { saveChanges = it })
                        Text("Sačuvaj i izmene u profilu: $labels")
                    }
                }
            }
            item {
                Row(horizontalArrangement = Arrangement.spacedBy(8.dp), modifier = Modifier.padding(top = 8.dp)) {
                    OutlinedButton(onClick = { confirming = null }, enabled = !saving) { Text("Izmeni") }
                    Button(enabled = !saving, onClick = {
                        saving = true
                        scope.launch {
                            val id = withContext(Dispatchers.IO) {
                                val profileStore = ProfileServices.profile(context)
                                val toLearn = changes.fresh + if (saveChanges) changes.changed else emptyMap()
                                form.fields.filter { it.key in toLearn }.forEach { profileStore.save(it, toLearn.getValue(it.key)) }
                                val submissionId = UUID.randomUUID()
                                PreparedServices.responses(context).add(
                                    PreparedResponse(
                                        submissionId = submissionId,
                                        processId = form.process.processId,
                                        institutionName = form.process.institutionName,
                                        processName = form.process.processName,
                                        payloadJson = form.submission(values, submissionId),
                                        processFieldsJson = form.process.json,
                                        createdAtMillis = System.currentTimeMillis(),
                                    ),
                                )
                                submissionId
                            }
                            onPrepared(id)
                        }
                    }) { Text("Potvrdi") }
                }
            }
        }
    }
}

@Composable
private fun ProcessHeader(form: ProcessForm) {
    Column(Modifier.padding(bottom = 8.dp)) {
        Text(form.process.institutionName, style = MaterialTheme.typography.bodyMedium)
        Text(form.process.processName, style = MaterialTheme.typography.titleLarge)
    }
}

@Composable
private fun FieldCard(
    field: FieldSpec,
    draft: FieldDraft?,
    supported: Boolean,
    fromProfile: Boolean,
    missing: Boolean,
    problem: Reason?,
    onDraftChange: (FieldDraft) -> Unit,
) {
    val highlight = missing || problem != null
    Card(
        colors = CardDefaults.cardColors(
            containerColor = if (highlight) MaterialTheme.colorScheme.errorContainer else MaterialTheme.colorScheme.surfaceVariant,
        ),
        modifier = Modifier.fillMaxWidth(),
    ) {
        Column(Modifier.padding(12.dp), verticalArrangement = Arrangement.spacedBy(4.dp)) {
            if (!supported || draft == null) {
                Text("${field.label}: ovaj tip polja aplikacija ne podržava.${if (field.required) " Obratite se šalteru." else ""}")
                return@Column
            }
            when {
                fromProfile && !highlight -> Text("iz profila", style = MaterialTheme.typography.labelSmall, color = MaterialTheme.colorScheme.primary)
                missing -> Text("nedostaje", style = MaterialTheme.typography.labelSmall, color = MaterialTheme.colorScheme.error)
            }
            FieldInput(field, draft, onDraftChange, error = problem?.let { FieldRules.message(field, it) })
        }
    }
}
