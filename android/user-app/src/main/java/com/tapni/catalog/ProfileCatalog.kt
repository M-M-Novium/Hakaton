package com.tapni.catalog

import android.content.Context
import com.google.gson.JsonParser

data class CatalogField(val key: String, val label: String, val type: String)
data class CatalogGroup(val id: String, val label: String, val fields: List<CatalogField>)

/** Reads the bundled copy of the repository catalog without maintaining a second key list. */
object ProfileCatalog {
    fun load(context: Context): List<CatalogGroup> =
        context.assets.open("catalog/profile-keys.json").bufferedReader(Charsets.UTF_8).use {
            parse(it.readText())
        }

    fun parse(json: String): List<CatalogGroup> {
        val root = JsonParser.parseString(json).asJsonObject
        val groups = root.getAsJsonArray("groups").map { group ->
            val item = group.asJsonObject
            val id = item.get("id").asString
            CatalogGroup(id, item.getAsJsonObject("labels").get("lat").asString, emptyList())
        }
        require(groups.map { it.id }.distinct().size == groups.size) { "Duplicate catalog group" }

        val fields = root.getAsJsonArray("profile_keys").map { field ->
            val item = field.asJsonObject
            CatalogField(
                key = item.get("key").asString,
                label = item.getAsJsonObject("labels").get("lat").asString,
                type = item.get("type").asString
            )
        }
        require(fields.map { it.key }.distinct().size == fields.size) { "Duplicate profile key" }
        val byGroup = fields.groupBy { it.key.substringBefore('.') }
        require(byGroup.keys.all { group -> groups.any { it.id == group } }) { "Unknown catalog group" }
        return groups.map { it.copy(fields = byGroup[it.id].orEmpty()) }
    }
}
