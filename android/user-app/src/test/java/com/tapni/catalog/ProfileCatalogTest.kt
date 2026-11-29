package com.tapni.catalog

import com.google.gson.JsonParser
import org.junit.Assert.assertArrayEquals
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Test
import java.io.File

class ProfileCatalogTest {
    @Test fun packagedCatalogHasExactlyTheRepositoryKeysAndGroups() {
        val source = File(requireNotNull(System.getProperty("tapni.catalog.source")))
        val packaged = File(requireNotNull(System.getProperty("tapni.catalog.packaged")))
        assertTrue(packaged.isFile)
        assertArrayEquals(source.readBytes(), packaged.readBytes())

        val root = JsonParser.parseString(source.readText(Charsets.UTF_8)).asJsonObject
        val expectedKeys = root.getAsJsonArray("profile_keys")
            .map { it.asJsonObject.get("key").asString }
        val expectedGroups = root.getAsJsonArray("groups")
            .map { it.asJsonObject.get("id").asString }
        val parsed = ProfileCatalog.parse(packaged.readText(Charsets.UTF_8))

        assertFalse(expectedKeys.isEmpty())
        assertEquals(expectedGroups, parsed.map { it.id })
        val actualKeys = parsed.flatMap { it.fields }.map { it.key }
        assertEquals(expectedKeys.size, actualKeys.size)
        assertEquals(expectedKeys.toSet(), actualKeys.toSet())
        assertTrue(File(packaged.parentFile, "field-types.json").isFile)
        assertTrue(File(packaged.parentFile, "catalog.schema.json").isFile)
    }
}
