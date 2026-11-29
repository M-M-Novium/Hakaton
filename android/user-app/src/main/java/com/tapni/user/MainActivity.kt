package com.tapni.user

import android.os.Bundle
import androidx.annotation.DrawableRes
import androidx.compose.animation.core.animateFloatAsState
import androidx.compose.animation.core.tween
import androidx.compose.foundation.Image
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.material3.CircularProgressIndicator
import androidx.compose.material3.Icon
import androidx.compose.material3.Surface
import androidx.compose.ui.Alignment
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.graphicsLayer
import androidx.compose.ui.res.colorResource
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.Dp
import androidx.core.splashscreen.SplashScreen.Companion.installSplashScreen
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

private enum class Section(val title: String, val subtitle: String, @DrawableRes val icon: Int) {
    PROFILE("Profil", "Vaši podaci, samo na ovom telefonu", R.drawable.ic_nav_profile),
    SCAN("Skeniraj", "QR kod procesa sa šaltera", R.drawable.ic_nav_scan),
    PREPARED("Pripremljeno", "Odgovori koji čekaju prislanjanje", R.drawable.ic_nav_prepared),
    HISTORY("Istorija", "Predati odgovori", R.drawable.ic_nav_history)
}

// FragmentActivity: BiometricPrompt hosts its prompt in a fragment.
class MainActivity : FragmentActivity() {
    private val gate by lazy { UnlockGate(AndroidDeviceLock(this)) }

    override fun onCreate(savedInstanceState: Bundle?) {
        // System splash (the app mark on the brand green) until the first frame; then Theme.TapNi.
        installSplashScreen()
        super.onCreate(savedInstanceState)
        CrashLog.install(this)
        setContent {
            TapNiTheme {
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
        BrandScreen(failed = storageReady == false)
        return
    }

    Scaffold(
        bottomBar = {
            NavigationBar {
                Section.entries.forEach { item ->
                    NavigationBarItem(
                        selected = section == item,
                        onClick = { selected = item.name },
                        icon = { Icon(painterResource(item.icon), contentDescription = null) },
                        label = { Text(item.title) }
                    )
                }
            }
        }
    ) { padding ->
        Column(
            modifier = Modifier.fillMaxSize().padding(padding).padding(horizontal = 24.dp, vertical = 16.dp),
            verticalArrangement = Arrangement.spacedBy(16.dp)
        ) {
            SectionHeader(section)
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

/** The app mark: the launcher icon's foreground on the brand green. */
@Composable
private fun BrandMark(size: Dp) {
    Box(
        modifier = Modifier.size(size).clip(CircleShape).background(colorResource(R.color.ic_launcher_background)),
        contentAlignment = Alignment.Center,
    ) {
        Image(painterResource(R.drawable.ic_launcher_foreground), contentDescription = null, modifier = Modifier.fillMaxSize())
    }
}

@Composable
private fun SectionHeader(section: Section) {
    Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(12.dp)) {
        BrandMark(40.dp)
        Column {
            Text(section.title, style = MaterialTheme.typography.headlineSmall)
            Text(section.subtitle, style = MaterialTheme.typography.bodyMedium, color = MaterialTheme.colorScheme.onSurfaceVariant)
        }
    }
}

/** Shown while the encrypted storage opens (right after the system splash), or when it cannot be opened. */
@Composable
private fun BrandScreen(failed: Boolean) {
    var shown by remember { mutableStateOf(false) }
    LaunchedEffect(Unit) { shown = true }
    val alpha by animateFloatAsState(if (shown) 1f else 0f, animationSpec = tween(450), label = "brand-alpha")
    val scale by animateFloatAsState(if (shown) 1f else 0.85f, animationSpec = tween(450), label = "brand-scale")
    Surface(modifier = Modifier.fillMaxSize(), color = MaterialTheme.colorScheme.background) {
        Column(
            modifier = Modifier.fillMaxSize().padding(32.dp).graphicsLayer { this.alpha = alpha; scaleX = scale; scaleY = scale },
            horizontalAlignment = Alignment.CenterHorizontally,
            verticalArrangement = Arrangement.Center,
        ) {
            BrandMark(112.dp)
            Spacer(Modifier.height(24.dp))
            Text("TapNi", style = MaterialTheme.typography.displaySmall, color = MaterialTheme.colorScheme.primary)
            Spacer(Modifier.height(8.dp))
            Text(
                "Obrazac popunjen jednim dodirom. Vaši podaci ostaju na telefonu.",
                style = MaterialTheme.typography.bodyLarge,
                color = MaterialTheme.colorScheme.onSurfaceVariant,
                textAlign = TextAlign.Center,
            )
            Spacer(Modifier.height(32.dp))
            if (failed) {
                Text("Zaštićeno skladište nije dostupno.", color = MaterialTheme.colorScheme.error, textAlign = TextAlign.Center)
            } else {
                CircularProgressIndicator(modifier = Modifier.size(28.dp), strokeWidth = 3.dp)
                Spacer(Modifier.height(12.dp))
                Text("Otvaranje zaštićenog skladišta…", style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
            }
        }
    }
}
