package com.example.nfcbridge.util

import android.content.Context
import java.text.SimpleDateFormat
import java.util.Date
import java.util.Locale

object ModeStore {
    fun current(context:Context)=context.getSharedPreferences("mode",0).getString("role","HOME") ?: "HOME"
    fun set(context:Context,mode:String){context.getSharedPreferences("mode",0).edit().putString("role",mode).commit()}
}
object AppEvents {
    private val entries=mutableListOf<String>()
    @Synchronized fun log(context:Context,role:String,message:String) {
        val time=SimpleDateFormat("HH:mm:ss.SSS",Locale.US).format(Date())
        entries.add("[$time] $role $message")
        while(entries.size>100)entries.removeAt(0)
    }
    @Synchronized fun snapshot(role:String):String=entries.filter{it.contains(" $role ")}.takeLast(35).joinToString("\n")
    @Synchronized fun latest(role:String):String=entries.lastOrNull{it.contains(" $role ")}?:"—"
    @Synchronized fun clear(){entries.clear()}
}
