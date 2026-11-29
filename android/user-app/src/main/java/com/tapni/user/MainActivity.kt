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
import com.tapni.client.ClientRecord
import com.tapni.client.ClientRepository
import com.tapni.catalog.CatalogGroup
import com.tapni.catalog.ProfileCatalog
import com.tapni.nfc.NfcAvailability
import com.tapni.storage.DatabaseProvider
import com.tapni.util.ModeStore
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
    private val store by lazy { ClientRepository(this) }

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        ModeStore.set(this, "CLIENT")
        setContent {
            MaterialTheme {
                TapNiApp(store)
            }
        }
    }
}

@Composable
private fun TapNiApp(store: ClientRepository) {
    val context = LocalContext.current
    var storageReady: Boolean? by remember { mutableStateOf(null) }
    var selected by rememberSaveable { mutableStateOf(Section.PROFILE.name) }
    val section = Section.entries.first { it.name == selected }

    LaunchedEffect(Unit) {
        storageReady = withContext(Dispatchers.IO) {
            runCatching {
                DatabaseProvider.get(context).openHelper.writableDatabase
                store.get() // Migrate the previous NFC demo file into the encrypted database.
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
                    Section.PREPARED -> PreparedScreen(store)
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

@Composable
private fun PreparedScreen(store: ClientRepository) {
    val context = LocalContext.current
    val scope = rememberCoroutineScope()
    var record: ClientRecord? by remember { mutableStateOf(null) }
    var nfcStatus by remember { mutableStateOf("") }

    LaunchedEffect(store) {
        while (true) {
            record = withContext(Dispatchers.IO) { store.get() }
            nfcStatus = NfcAvailability.from(context).message
            delay(500)
        }
    }

    Column(
        modifier = Modifier.fillMaxSize().verticalScroll(rememberScrollState()),
        verticalArrangement = Arrangement.spacedBy(16.dp)
    ) {
        Text(nfcStatus)
        Text(
            when {
                record == null -> "Nema pripremljenih odgovora."
                record?.responseText == null -> "Probni zahtev je primljen sa terminala."
                else -> "Probni odgovor je spreman za predaju."
            }
        )

        Spacer(Modifier.height(8.dp))
        Text("NFC proba iz zadatka 9.2", style = MaterialTheme.typography.titleMedium)
        Text("Za probu sa terminalom telefon mora biti otključan.")
        Button(
            onClick = {
                record?.let { current -> scope.launch {
                    record = withContext(Dispatchers.IO) {
                        store.prepareResponse(
                            current.requestId,
                            JSONObject().put("message", "TapNi NFC test").toString()
                        )
                        store.get()
                    }
                } }
            },
            enabled = record != null && record?.responseText == null,
            modifier = Modifier.fillMaxWidth()
        ) {
            Text("Pripremi probni odgovor")
        }
        Button(
            onClick = {
                record?.let { current -> scope.launch {
                    record = withContext(Dispatchers.IO) {
                        store.clear(current.requestId)
                        store.get()
                    }
                } }
            },
            enabled = record != null,
            modifier = Modifier.fillMaxWidth()
        ) {
            Text("Obriši probni odgovor")
        }
    }
}
