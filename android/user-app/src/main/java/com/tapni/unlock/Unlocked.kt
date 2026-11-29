package com.tapni.unlock

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.material3.Button
import androidx.compose.material3.Card
import androidx.compose.material3.CardDefaults
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp
import androidx.compose.ui.platform.LocalLifecycleOwner
import androidx.lifecycle.Lifecycle
import androidx.lifecycle.repeatOnLifecycle

/** Shows [content] only after the phone's lock was passed, or with a warning on a phone without any lock. */
@Composable
fun Unlocked(gate: UnlockGate, content: @Composable () -> Unit) {
    val state by gate.state.collectAsState()
    val lifecycleOwner = LocalLifecycleOwner.current
    // Ask only while the app is in front: BiometricPrompt silently refuses to start after onSaveInstanceState.
    LaunchedEffect(lifecycleOwner) {
        lifecycleOwner.repeatOnLifecycle(Lifecycle.State.RESUMED) {
            gate.state.collect { if (it == GateState.Locked) gate.unlock() }
        }
    }
    when (val current = state) {
        GateState.Unlocked -> content()
        GateState.Unprotected -> Column(verticalArrangement = Arrangement.spacedBy(12.dp)) {
            Card(colors = CardDefaults.cardColors(containerColor = MaterialTheme.colorScheme.errorContainer)) {
                Text(
                    "Telefon nema zaključavanje ekrana, pa su podaci u aplikaciji manje zaštićeni. Podesite PIN, šablon ili otisak prsta u podešavanjima telefona.",
                    modifier = Modifier.padding(12.dp),
                    style = MaterialTheme.typography.bodySmall,
                )
            }
            content()
        }
        GateState.Locked, GateState.Unlocking -> LockedMessage("Otključajte aplikaciju da biste videli podatke.", gate)
        is GateState.Refused -> LockedMessage("${current.message} Podaci nisu prikazani.", gate)
    }
}

@Composable
private fun LockedMessage(text: String, gate: UnlockGate) {
    Column(
        modifier = Modifier.fillMaxSize(),
        verticalArrangement = Arrangement.spacedBy(16.dp, Alignment.CenterVertically),
        horizontalAlignment = Alignment.CenterHorizontally,
    ) {
        Text(text, textAlign = TextAlign.Center)
        Button(onClick = gate::unlock, modifier = Modifier.fillMaxWidth()) { Text("Otključaj") }
    }
}
