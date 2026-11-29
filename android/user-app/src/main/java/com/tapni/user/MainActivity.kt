package com.tapni.user

import android.os.Bundle
import androidx.fragment.app.FragmentActivity
import com.tapni.unlock.AndroidDeviceLock
import com.tapni.unlock.UnlockGate
import com.tapni.unlock.Unlocked
import androidx.activity.compose.setContent
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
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
import androidx.compose.runtime.setValue
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.unit.dp
import com.tapni.catalog.CatalogGroup
import com.tapni.catalog.ProfileCatalog
import com.tapni.prepared.PreparedScreen
import com.tapni.process.ScanScreen
import java.util.UUID
import com.tapni.profile.ProfileScreen
import com.tapni.storage.DatabaseProvider
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext

private enum class Section(val title: String, val symbol: String) {
    PROFILE("Profil", "P"),
    SCAN("Skeniraj", "S"),
    PREPARED("Pripremljeno", "✓"),
    HISTORY("Istorija", "I")
}

// FragmentActivity: BiometricPrompt hosts its prompt in a fragment.
class MainActivity : FragmentActivity() {
    private val gate by lazy { UnlockGate(AndroidDeviceLock(this)) }

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        CrashLog.install(this)
        setContent {
            MaterialTheme {
                TapNiApp(gate)
                LastCrashDialog()
            }
        }
    }

    override fun onStop() {
        super.onStop()
        gate.onBackground()
    }
}

@Composable
private fun TapNiApp(gate: UnlockGate) {
    val context = LocalContext.current
    var storageReady: Boolean? by remember { mutableStateOf(null) }
    var selected by rememberSaveable { mutableStateOf(Section.PROFILE.name) }
    var justPrepared: String? by rememberSaveable { mutableStateOf(null) }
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
                    Section.PROFILE -> Unlocked(gate) { ProfileScreen() }
                    Section.SCAN -> Unlocked(gate) {
                        ScanScreen(onPrepared = { id ->
                            justPrepared = id.toString()
                            selected = Section.PREPARED.name
                        })
                    }
                    Section.PREPARED -> Unlocked(gate) {
                        PreparedScreen(openFirst = justPrepared?.let(UUID::fromString))
                        LaunchedEffect(Unit) { justPrepared = null }
                    }
                    Section.HISTORY -> Text("Nema predatih odgovora.")
                }
            }
        }
    }
}



