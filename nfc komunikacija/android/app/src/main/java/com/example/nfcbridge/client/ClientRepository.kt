package com.example.nfcbridge.client

import android.content.Context
import android.util.AtomicFile
import org.json.JSONObject
import java.io.File
import java.util.UUID

data class ClientRecord(val requestId:UUID,val requestText:String,val responseText:String?)
interface ClientStore { fun get():ClientRecord?; fun saveRequest(id:UUID,text:String); fun prepareResponse(id:UUID,text:String); fun clear(id:UUID) }

class ClientRepository(context:Context):ClientStore {
    private val file=File(context.filesDir,"client-request.json")
    private val atomic=AtomicFile(file)
    @Synchronized override fun get():ClientRecord? {
        if(!file.exists())return null
        val o=JSONObject(atomic.openRead().use{it.readBytes().toString(Charsets.UTF_8)})
        return ClientRecord(UUID.fromString(o.getString("requestId")),o.getString("requestText"),if(o.isNull("responseText"))null else o.getString("responseText"))
    }
    @Synchronized private fun write(record:ClientRecord) {
        val o=JSONObject().put("requestId",record.requestId.toString()).put("requestText",record.requestText).put("responseText",record.responseText)
        val output=atomic.startWrite()
        try{output.write(o.toString().toByteArray(Charsets.UTF_8));atomic.finishWrite(output)}catch(e:Exception){atomic.failWrite(output);throw e}
    }
    @Synchronized override fun saveRequest(id:UUID,text:String) { val old=get();require(old==null||old.requestId==id) { "REQUEST_ALREADY_ACTIVE" };write(ClientRecord(id,text,null)) }
    @Synchronized override fun prepareResponse(id:UUID,text:String) { val old=get()?:throw IllegalStateException("NO_REQUEST");require(old.requestId==id);write(old.copy(responseText=text)) }
    @Synchronized override fun clear(id:UUID) { if(get()?.requestId==id)atomic.delete() }
}
