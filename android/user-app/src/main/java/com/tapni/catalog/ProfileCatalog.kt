package com.tapni.catalog

import android.content.Context
import com.tapni.profile.FieldOption
import com.tapni.profile.FieldSpec
import com.tapni.profile.ValidationRules
import org.json.JSONArray
import org.json.JSONObject

data class CatalogField(val key: String, val label: String, val type: String)
data class CatalogGroup(val id: String, val label: String, val fields: List<CatalogField>)

/** Reads the bundled copy of the repository catalog without maintaining a second key list. */
object ProfileCatalog {
    fun load(context: Context): List<CatalogGroup> =
        context.assets.open("catalog/profile-keys.json").bufferedReader(Charsets.UTF_8).use {
            parse(it.readText())
        }

    fun parse(json: String): List<CatalogGroup> {
        val root = JSONObject(json)
        val groupArray = root.getJSONArray("groups")
        val groups = (0 until groupArray.length()).map { index ->
            val item = groupArray.getJSONObject(index)
            val id = item.getString("id")
            CatalogGroup(id, item.getJSONObject("labels").getString("lat"), emptyList())
        }
        require(groups.map { it.id }.distinct().size == groups.size) { "Duplicate catalog group" }

        val fieldArray = root.getJSONArray("profile_keys")
        val fields = (0 until fieldArray.length()).map { index ->
            val item = fieldArray.getJSONObject(index)
            CatalogField(
                key = item.getString("key"),
                label = item.getJSONObject("labels").getString("lat"),
                type = item.getString("type")
            )
        }
        require(fields.map { it.key }.distinct().size == fields.size) { "Duplicate profile key" }
        val byGroup = fields.groupBy { it.key.substringBefore('.') }
        require(byGroup.keys.all { group -> groups.any { it.id == group } }) { "Unknown catalog group" }
        return groups.map { it.copy(fields = byGroup[it.id].orEmpty()) }
    }

    fun loadSpecs(context: Context): Map<String, FieldSpec> =
        context.assets.open("catalog/profile-keys.json").bufferedReader(Charsets.UTF_8).use {
            parseSpecs(it.readText())
        }

    /** Every profile key with its type, options and validation rule, as the app checks values against them. */
    fun parseSpecs(json: String): Map<String, FieldSpec> {
        val keys = JSONObject(json).getJSONArray("profile_keys")
        return (0 until keys.length()).associate { index ->
            val item = keys.getJSONObject(index)
            val key = item.getString("key")
            key to FieldSpec(
                key = key,
                type = item.getString("type"),
                label = item.getJSONObject("labels").getString("lat"),
                required = false,
                options = FieldSpecJson.options(item.optJSONArray("options")),
                validation = FieldSpecJson.validation(item.optJSONObject("validation")),
            )
        }
    }
}

/** Reads `options` and `validation` in the shape shared by the catalog and field descriptors. */
object FieldSpecJson {
    fun options(array: JSONArray?): List<FieldOption> = array?.let { list ->
        (0 until list.length()).map { index ->
            val option = list.getJSONObject(index)
            // Catalog options carry `labels` per script; field descriptors carry one `label`.
            val label = option.optJSONObject("labels")?.optString("lat")?.takeIf { it.isNotEmpty() } ?: option.optString("label", option.getString("value"))
            FieldOption(option.getString("value"), label)
        }
    }.orEmpty()

    fun validation(json: JSONObject?): ValidationRules? = json?.let {
        ValidationRules(
            pattern = it.optString("pattern").takeIf(String::isNotEmpty),
            minLength = if (it.has("min_length")) it.getInt("min_length") else null,
            maxLength = if (it.has("max_length")) it.getInt("max_length") else null,
            min = if (it.has("min")) it.getDouble("min") else null,
            max = if (it.has("max")) it.getDouble("max") else null,
            message = it.optString("message").takeIf(String::isNotEmpty),
        )
    }
}
