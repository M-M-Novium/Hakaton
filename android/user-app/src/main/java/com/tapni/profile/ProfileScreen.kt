package com.tapni.profile

import android.content.Context
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.unit.dp
import com.tapni.catalog.CatalogGroup
import com.tapni.catalog.ProfileCatalog
import com.tapni.nfc.HceSlot
import com.tapni.storage.DatabaseProvider
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext

/** The app's one profile over the encrypted database and the bundled catalog. */
object ProfileServices {
    @Volatile private var instance: Profile? = null

    fun profile(context: Context): Profile = instance ?: synchronized(this) {
        instance ?: Profile(
            RoomProfileStore(DatabaseProvider.get(context).profileDao()),
            ProfileCatalog.loadSpecs(context.applicationContext),
        ).also { instance = it }
    }

    /** Profile, prepared responses and history: everything the app keeps about the user. */
    fun eraseAll(context: Context) {
        HceSlot.slot.withdraw()
        DatabaseProvider.get(context).clearAllTables()
    }
}

private data class ProfileContent(val groups: List<CatalogGroup>, val values: Map<String, FieldValue>)

/** "Profil" (mvp-flow-a 7.2): catalog groups with the saved values; tap a field to enter, change or remove it. */
@Composable
fun ProfileScreen() {
    val context = LocalContext.current
    val scope = rememberCoroutineScope()
    var content: ProfileContent? by remember { mutableStateOf(null) }
    var loadFailed by remember { mutableStateOf(false) }
    var reload by remember { mutableIntStateOf(0) }
    var editing: FieldSpec? by remember { mutableStateOf(null) }
    var confirmErase by remember { mutableStateOf(false) }
    var notice: String? by remember { mutableStateOf(null) }

    LaunchedEffect(reload) {
        val result = withContext(Dispatchers.IO) {
            runCatching { ProfileContent(ProfileCatalog.load(context), ProfileServices.profile(context).all()) }
        }
        content = result.getOrNull()
        loadFailed = result.isFailure
    }

    val loaded = content
    when {
        loadFailed -> Text("Profil nije dostupan.")
        loaded == null -> Text("Učitavanje profila…")
        else -> LazyColumn(modifier = Modifier.fillMaxSize(), verticalArrangement = Arrangement.spacedBy(4.dp)) {
            item {
                Text(
                    "Podaci ostaju samo na ovom telefonu, šifrovani. Dodirnite polje da unesete ili izmenite vrednost.",
                    style = MaterialTheme.typography.bodyMedium,
                )
            }
            notice?.let { text ->
                item(key = "notice") { Notice(text, onDismiss = { notice = null }) }
            }
            loaded.groups.forEach { group ->
                item(key = "group:${group.id}") {
                    Text(group.label, style = MaterialTheme.typography.titleMedium, modifier = Modifier.padding(top = 16.dp, bottom = 4.dp))
                }
                items(group.fields, key = { it.key }) { field ->
                    val spec = ProfileServices.profile(context).specFor(field.key) ?: return@items
                    ProfileRow(spec, loaded.values[field.key], onClick = { editing = spec })
                }
            }
            item {
                OutlinedButton(onClick = { confirmErase = true }, modifier = Modifier.fillMaxWidth().padding(top = 24.dp)) {
                    Text("Obriši sve podatke")
                }
            }
        }
    }

    editing?.let { spec ->
        EditFieldDialog(
            spec = spec,
            current = content?.values?.get(spec.key),
            onSave = { value ->
                scope.launch {
                    val profile = ProfileServices.profile(context)
                    val outcome = withContext(Dispatchers.IO) { profile.saveAndDerive(spec, value) }
                    if (outcome.refused == null) {
                        editing = null
                        notice = outcome.derived.takeIf { it.isNotEmpty() }?.let { keys ->
                            "Iz JMBG-a su popunjeni: " + keys.joinToString(", ") { profile.specFor(it)?.label ?: it } + "."
                        }
                        reload++
                    }
                }
            },
            onRemove = {
                scope.launch {
                    withContext(Dispatchers.IO) { ProfileServices.profile(context).delete(spec.key) }
                    editing = null
                    reload++
                }
            },
            onDismiss = { editing = null },
        )
    }

    if (confirmErase) {
        AlertDialog(
            onDismissRequest = { confirmErase = false },
            title = { Text("Obrisati sve podatke?") },
            text = { Text("Sa telefona se brišu profil, pripremljeni odgovori i istorija. Ovo ne može da se poništi.") },
            confirmButton = {
                TextButton(onClick = {
                    confirmErase = false
                    scope.launch {
                        withContext(Dispatchers.IO) { ProfileServices.eraseAll(context) }
                        reload++
                    }
                }) { Text("Obriši sve") }
            },
            dismissButton = { TextButton(onClick = { confirmErase = false }) { Text("Odustani") } },
        )
    }
}

@Composable
private fun Notice(text: String, onDismiss: () -> Unit) {
    Surface(
        color = MaterialTheme.colorScheme.primaryContainer,
        contentColor = MaterialTheme.colorScheme.onPrimaryContainer,
        shape = MaterialTheme.shapes.medium,
        modifier = Modifier.fillMaxWidth().padding(top = 12.dp),
    ) {
        Row(modifier = Modifier.padding(start = 16.dp, top = 4.dp, bottom = 4.dp, end = 4.dp), verticalAlignment = Alignment.CenterVertically) {
            Text(text, style = MaterialTheme.typography.bodyMedium, modifier = Modifier.weight(1f))
            TextButton(onClick = onDismiss) { Text("U redu") }
        }
    }
}

@Composable
private fun ProfileRow(spec: FieldSpec, value: FieldValue?, onClick: () -> Unit) {
    Column(modifier = Modifier.fillMaxWidth().clickable(onClick = onClick).padding(vertical = 8.dp)) {
        Text(spec.label, style = MaterialTheme.typography.bodyLarge)
        Text(
            value?.let { displayValue(spec, it) } ?: "nije uneto",
            style = MaterialTheme.typography.bodyMedium,
            color = if (value == null) MaterialTheme.colorScheme.onSurfaceVariant else MaterialTheme.colorScheme.primary,
        )
    }
    HorizontalDivider()
}

@Composable
private fun EditFieldDialog(
    spec: FieldSpec,
    current: FieldValue?,
    onSave: (FieldValue) -> Unit,
    onRemove: () -> Unit,
    onDismiss: () -> Unit,
) {
    var draft by remember(spec.key) { mutableStateOf(FieldDrafts.fromValue(spec, current)) }
    var error: String? by remember(spec.key) { mutableStateOf(null) }
    AlertDialog(
        onDismissRequest = onDismiss,
        title = { Text(spec.label) },
        text = {
            Column(modifier = Modifier.verticalScroll(rememberScrollState())) {
                FieldInput(spec, draft, onDraftChange = { draft = it; error = null }, error = error)
            }
        },
        confirmButton = {
            TextButton(onClick = {
                when (val result = FieldDrafts.toValue(spec, draft)) {
                    is DraftResult.Value -> onSave(result.value)
                    is DraftResult.Invalid -> error = FieldRules.message(spec, result.reason)
                    DraftResult.Empty -> if (current != null) onRemove() else onDismiss()
                }
            }) { Text("Sačuvaj") }
        },
        dismissButton = {
            Column {
                if (current != null) TextButton(onClick = onRemove) { Text("Obriši vrednost") }
                TextButton(onClick = onDismiss) { Text("Odustani") }
            }
        },
    )
}

/** How a saved value reads on screen: option labels, DD.MM.YYYY dates, Da/Ne. */
fun displayValue(spec: FieldSpec, value: FieldValue): String {
    fun label(option: String) = spec.options.firstOrNull { it.value == option }?.label ?: option
    return when (value) {
        is FieldValue.Flag -> if (value.flag) "Da" else "Ne"
        is FieldValue.Choices -> value.values.joinToString(", ", transform = ::label)
        is FieldValue.Text -> if (spec.options.isNotEmpty()) label(value.text) else (FieldDrafts.fromValue(spec, value) as? FieldDraft.Typed)?.text ?: value.text
        is FieldValue.Number -> (FieldDrafts.fromValue(spec, value) as? FieldDraft.Typed)?.text ?: value.number.toString()
    }
}
