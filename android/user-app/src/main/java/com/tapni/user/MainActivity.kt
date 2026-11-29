package com.tapni.user

import android.os.Bundle
import androidx.activity.ComponentActivity
import androidx.activity.compose.setContent
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.Button
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.NavigationBar
import androidx.compose.material3.NavigationBarItem
import androidx.compose.material3.Scaffold
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.setValue
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.unit.dp
import androidx.compose.runtime.DisposableEffect
import com.tapni.nfc.HceSlot
import com.tapni.protocol.ReadyResponse
import com.tapni.catalog.CatalogGroup
import com.tapni.catalog.ProfileCatalog
import com.tapni.nfc.NfcAvailability
import com.tapni.storage.DatabaseProvider
import java.util.UUID
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.delay
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext
import org.json.JSONObject

private enum class Section(val title: String, val symbol: String) {
    PROFILE("Profil", "P"),
    SCAN("Skeniraj", "S"),
    PREPARED("Pripremljeno", "✓"),
    HISTORY("Istorija", "I")
}

class MainActivity : ComponentActivity() {
    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        setContent {
            MaterialTheme {
                TapNiApp()
            }
        }
    }
}

@Composable
private fun TapNiApp() {
    val context = LocalContext.current
    var storageReady: Boolean? by remember { mutableStateOf(null) }
    var selected by rememberSaveable { mutableStateOf(Section.PROFILE.name) }
    val section = Section.entries.first { it.name == selected }

    LaunchedEffect(Unit) {
        storageReady = withContext(Dispatchers.IO) {
            runCatching {
                DatabaseProvider.get(context).openHelper.writableDatabase
                true
            }.getOrDefault(false)
        }
    }

    if (storageReady != true) {
        Text(if (storageReady == null) "Otvaranje zaštićenog skladišta…" else "Zaštićeno skladište nije dostupno.")
        return
    }

    Scaffold(
        bottomBar = {
            NavigationBar {
                Section.entries.forEach { item ->
                    NavigationBarItem(
                        selected = section == item,
                        onClick = { selected = item.name },
                        icon = { Text(item.symbol) },
                        label = { Text(item.title) }
                    )
                }
            }
        }
    ) { padding ->
        Column(
            modifier = Modifier.fillMaxSize().padding(padding).padding(24.dp),
            verticalArrangement = Arrangement.spacedBy(16.dp)
        ) {
            Text(section.title, style = MaterialTheme.typography.headlineMedium)
            Box(Modifier.weight(1f).fillMaxWidth()) {
                when (section) {
                    Section.PROFILE -> ProfileScreen()
                    Section.SCAN -> Text("Skeniranje procesa još nije dostupno.")
                    Section.PREPARED -> PreparedScreen()
                    Section.HISTORY -> Text("Nema predatih odgovora.")
                }
            }
        }
    }
}

@Composable
private fun ProfileScreen() {
    val context = LocalContext.current
    var groups: List<CatalogGroup>? by remember { mutableStateOf(null) }
    var loadFailed by remember { mutableStateOf(false) }

    LaunchedEffect(Unit) {
        val result = withContext(Dispatchers.IO) { runCatching { ProfileCatalog.load(context) } }
        groups = result.getOrNull()
        loadFailed = result.isFailure
    }

    when {
        loadFailed -> Text("Katalog polja nije dostupan.")
        groups == null -> Text("Učitavanje kataloga…")
        else -> LazyColumn(
            modifier = Modifier.fillMaxSize(),
            verticalArrangement = Arrangement.spacedBy(12.dp)
        ) {
            item { Text("Polja profila po grupama. Unos podataka dolazi u narednom koraku.") }
            groups.orEmpty().forEach { group ->
                item(key = "group:${group.id}") {
                    Text(group.label, style = MaterialTheme.typography.titleMedium)
                }
                items(group.fields, key = { it.key }) { field ->
                    Text(field.label)
                }
            }
        }
    }
}


/** Temporary one-tap probe until the "Prisloni telefon" screen (mvp-flow-a 8.4) offers real prepared responses. */
@Composable
private fun PreparedScreen() {
    val context = LocalContext.current
    val scope = rememberCoroutineScope()
    var offered: UUID? by remember { mutableStateOf(HceSlot.slot.current()?.submissionId) }
    var deliveredId: UUID? by remember { mutableStateOf(null) }
    var nfcStatus by remember { mutableStateOf("") }

    LaunchedEffect(Unit) {
        while (true) {
            nfcStatus = NfcAvailability.from(context).message
            delay(1_000)
        }
    }
    // Offered only while this screen is open; leaving it withdraws the response.
    DisposableEffect(Unit) {
        HceSlot.slot.onDelivered = { id -> scope.launch { deliveredId = id; offered = null } }
        onDispose {
            HceSlot.slot.onDelivered = {}
            HceSlot.slot.withdraw()
        }
    }

    Column(
        modifier = Modifier.fillMaxSize().verticalScroll(rememberScrollState()),
        verticalArrangement = Arrangement.spacedBy(16.dp)
    ) {
        Text(nfcStatus)
        Text(
            when {
                offered != null -> "Probni odgovor je spreman. Prislonite otključan telefon na terminal."
                deliveredId != null -> "Predato terminalu. Ishod saopštava radnik."
                else -> "Nema pripremljenih odgovora."
            }
        )

        Spacer(Modifier.height(8.dp))
        Text("NFC proba sa jednim prislanjanjem", style = MaterialTheme.typography.titleMedium)
        Text("Šalje izmišljen odgovor iz contracts/examples/submission.json sa novim identifikatorom.")
        Button(
            onClick = {
                val id = UUID.randomUUID()
                HceSlot.slot.offer(ReadyResponse(id, probeSubmission(id)))
                offered = id
                deliveredId = null
            },
            enabled = offered == null,
            modifier = Modifier.fillMaxWidth()
        ) {
            Text("Ponudi probni odgovor terminalu")
        }
        Button(
            onClick = {
                HceSlot.slot.withdraw()
                offered = null
            },
            enabled = offered != null,
            modifier = Modifier.fillMaxWidth()
        ) {
            Text("Povuci probni odgovor")
        }
    }
}

private fun probeSubmission(id: UUID): String = JSONObject()
    .put("v", 1)
    .put("submission_id", id.toString())
    .put("process_id", "0193f2a4-8a00-7c10-9e00-112233445566")
    .put(
        "values",
        JSONObject()
            .put("personal.first_name", "Đorđe")
            .put("personal.last_name", "Šćepanović")
            .put("contact.email", "djordje.simulacija@example.com")
    )
    .toString()
