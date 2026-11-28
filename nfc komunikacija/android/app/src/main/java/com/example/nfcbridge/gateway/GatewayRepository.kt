package com.example.nfcbridge.gateway

import android.content.Context
import android.util.AtomicFile
import org.json.JSONObject
import java.io.File
import java.util.UUID

data class GatewayRecord(val requestId:UUID,val requestText:String,val responseText:String?,val state:String)
class GatewayRepository(context:Context) {
    private val file=File(context.filesDir,"gateway-request.json")
    private val atomic=AtomicFile(file)
    @Synchronized fun get():GatewayRecord? { if(!file.exists())return null;val o=JSONObject(atomic.openRead().use{it.readBytes().toString(Charsets.UTF_8)});return GatewayRecord(UUID.fromString(o.getString("requestId")),o.getString("requestText"),if(o.isNull("responseText"))null else o.getString("responseText"),o.getString("state")) }
    @Synchronized private fun write(r:GatewayRecord){val o=JSONObject().put("requestId",r.requestId.toString()).put("requestText",r.requestText).put("responseText",r.responseText).put("state",r.state);val output=atomic.startWrite();try{output.write(o.toString().toByteArray(Charsets.UTF_8));atomic.finishWrite(output)}catch(e:Exception){atomic.failWrite(output);throw e}}
    @Synchronized fun accept(id:UUID,text:String):Boolean {val old=get();if(old?.requestId==id)return false;require(old==null||old.state=="COMPLETED"||old.state=="CANCELLED") { "REQUEST_ALREADY_ACTIVE" };write(GatewayRecord(id,text,null,"WAITING_FOR_FIRST_TAP"));return true}
    @Synchronized fun state(id:UUID,state:String){val old=get()?:return;if(old.requestId==id)write(old.copy(state=state))}
    @Synchronized fun response(id:UUID,text:String){val old=get()?:throw IllegalStateException("NO_REQUEST");require(old.requestId==id);write(old.copy(responseText=text,state="FORWARDING_RESPONSE"))}
    @Synchronized fun clear(){atomic.delete()}
}
