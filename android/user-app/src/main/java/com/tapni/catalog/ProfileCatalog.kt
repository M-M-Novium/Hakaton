package com.tapni.catalog

import android.content.Context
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
}
