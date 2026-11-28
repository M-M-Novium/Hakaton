package com.example.nfcbridge

import android.app.Activity
import android.content.pm.PackageManager
import android.graphics.Typeface
import android.nfc.NfcAdapter
import android.os.Bundle
import android.os.Handler
import android.os.Looper
import android.text.InputType
import android.view.ViewGroup
import android.widget.Button
import android.widget.EditText
import android.widget.LinearLayout
import android.widget.ScrollView
import android.widget.TextView
import com.example.nfcbridge.client.ClientRepository
import com.example.nfcbridge.gateway.GatewayCoordinator
import com.example.nfcbridge.protocol.ApduProtocol
import com.example.nfcbridge.util.AppEvents
import com.example.nfcbridge.util.ModeStore
import org.json.JSONObject

class MainActivity:Activity() {
    private var mode="HOME"
    private val ui=Handler(Looper.getMainLooper())
    private val adapter by lazy { NfcAdapter.getDefaultAdapter(this) }
    private val clientRepo by lazy { ClientRepository(this) }
    private var coordinator:GatewayCoordinator?=null
    private lateinit var content:LinearLayout
    private var status:TextView?=null;private var logs:TextView?=null
    private var requestPreview:TextView?=null;private var responsePreview:TextView?=null
    private var editor:EditText?=null;private var currentEditorId=""
    private var clientNotice=""
    private val refresh=object:Runnable{override fun run(){renderStatus();ui.postDelayed(this,350)}}
    override fun onCreate(savedInstanceState:Bundle?){super.onCreate(savedInstanceState);when(savedInstanceState?.getString("mode")){"GATEWAY"->{showGateway();coordinator?.savedUrl()?.takeIf{it.isNotBlank()}?.let{coordinator?.connect(it)}};"CLIENT"->showClient();else->showHome()};ui.post(refresh)}
    override fun onSaveInstanceState(outState:Bundle){outState.putString("mode",mode);super.onSaveInstanceState(outState)}
    override fun onDestroy(){ui.removeCallbacks(refresh);coordinator?.close();super.onDestroy()}
    override fun onResume(){super.onResume();if(mode=="GATEWAY")enableReader()}
    override fun onPause(){if(mode=="GATEWAY")adapter?.disableReaderMode(this);super.onPause()}
    override fun onBackPressed(){if(mode!="HOME")showHome() else super.onBackPressed()}
    private fun shell(title:String){
        val scroll=ScrollView(this);content=LinearLayout(this).apply{orientation=LinearLayout.VERTICAL;setPadding(28,24,28,40)}
        scroll.addView(content);setContentView(scroll)
        content.addView(TextView(this).apply{text=title;textSize=24f;setTypeface(null,Typeface.BOLD)},LinearLayout.LayoutParams(-1,-2).apply{bottomMargin=18})
    }
    private fun text(value:String,size:Float=15f):TextView=TextView(this).apply{text=value;textSize=size;setPadding(0,6,0,8)}
    private fun button(label:String,action:()->Unit){content.addView(Button(this).apply{text=label;setOnClickListener{action()}})}
    private fun field(label:String,lines:Int=1):EditText {content.addView(text(label));val e=EditText(this).apply{minLines=lines;inputType=InputType.TYPE_CLASS_TEXT or (if(lines>1)InputType.TYPE_TEXT_FLAG_MULTI_LINE else InputType.TYPE_TEXT_VARIATION_URI);setTextSize(14f)};content.addView(e,LinearLayout.LayoutParams(-1,if(lines>1)320 else ViewGroup.LayoutParams.WRAP_CONTENT));return e}
    private fun showHome(){
        if(mode=="GATEWAY")adapter?.disableReaderMode(this)
        coordinator?.close();coordinator=null;mode="HOME";ModeStore.set(this,mode);shell("NFC COMMUNICATION DEMO")
        content.addView(text("Select device role:"));button("NFC Gateway / Reader"){showGateway()};button("NFC Client / HCE"){showClient()}
        content.addView(text("Use fictional test data only. Phone B does not need Wi-Fi or Internet."))
    }
    private fun nfcStatus():String=when{adapter==null->"NFC_NOT_SUPPORTED";adapter?.isEnabled!=true->"NFC_DISABLED — enable NFC in phone settings";else->"NFC enabled"}
    private fun showGateway(){
        mode="GATEWAY";ModeStore.set(this,mode);coordinator=GatewayCoordinator(this){ui.post{renderStatus()}}
        shell("NFC GATEWAY")
        val address=field("Server address (ws://laptop-IP:8080)");address.setText(coordinator?.savedUrl())
        button("CONNECT"){try{coordinator?.connect(address.text.toString().trim())}catch(e:Exception){status?.text="Connection error: ${e.message}"}}
        button("DISCONNECT"){coordinator?.disconnect()}
        status=text("");content.addView(status)
        content.addView(text("Pending request",18f));requestPreview=text("—");content.addView(requestPreview)
        content.addView(text("Last response",18f));responsePreview=text("—");content.addView(responsePreview)
        button("CANCEL / RESET REQUEST"){coordinator?.cancel();renderStatus()}
        button("CLEAR LOGS"){AppEvents.clear();renderStatus()}
        content.addView(text("Communication logs",18f));logs=text("").apply{typeface=Typeface.MONOSPACE};content.addView(logs)
        button("CHANGE ROLE"){showHome()};enableReader();renderStatus()
    }
    private fun enableReader(){
        val nfc=adapter?:return
        if(!nfc.isEnabled)return
        try{nfc.enableReaderMode(this,{tag->coordinator?.onTag(tag)},NfcAdapter.FLAG_READER_NFC_A or NfcAdapter.FLAG_READER_SKIP_NDEF_CHECK,null)}
        catch(e:Exception){AppEvents.log(this,"GATEWAY","Reader Mode error: ${e.message}")}
    }
    private fun showClient(){
        mode="CLIENT";clientNotice="";ModeStore.set(this,mode);shell("NFC CLIENT")
        status=text("");content.addView(status)
        content.addView(text("Received JSON",18f));requestPreview=text("—").apply{typeface=Typeface.MONOSPACE};content.addView(requestPreview)
        editor=field("Editable response JSON",9)
        button("FORMAT JSON"){try{editor?.setText(JSONObject(editor?.text.toString()).toString(2));clientNotice="Valid JSON"}catch(e:Exception){clientNotice="INVALID_JSON: ${e.message}"};renderStatus()}
        button("VALIDATE JSON"){try{val value=JSONObject(editor?.text.toString());val size=value.toString().toByteArray(Charsets.UTF_8).size;require(size<=ApduProtocol.MAX_PAYLOAD){"PAYLOAD_TOO_LARGE"};clientNotice="Valid JSON object: $size bytes"}catch(e:Exception){clientNotice="INVALID_JSON: ${e.message}"};renderStatus()}
        button("APPLY MOCK RESPONSE"){try{val value=JSONObject(editor?.text.toString());if(value.optString("message")=="cao")value.put("message","zdravo")else if(value.has("fields")&&value.opt("fields") is JSONObject){val fields=value.getJSONObject("fields");for((key,v)in mapOf("firstName" to "Petar","lastName" to "Petrovic","address" to "Nis","purpose" to "NFC communication test"))if(fields.isNull(key))fields.put(key,v)}else value.put("_mockResponse","echo");editor?.setText(value.toString(2));clientNotice="Mock response applied; press PREPARE RESPONSE"}catch(e:Exception){clientNotice="Mock error: ${e.message}"};renderStatus()}
        button("PREPARE RESPONSE"){try{val r=clientRepo.get()?:throw IllegalStateException("No request received");val value=JSONObject(editor?.text.toString());val valueText=value.toString();require(valueText.toByteArray(Charsets.UTF_8).size<=ApduProtocol.MAX_PAYLOAD){"PAYLOAD_TOO_LARGE"};clientRepo.prepareResponse(r.requestId,valueText);AppEvents.log(this,"CLIENT","Response prepared for ${r.requestId}");clientNotice="Response ready. Bring the phones together again."}catch(e:Exception){clientNotice="INVALID_JSON: ${e.message}"};renderStatus()}
        button("RESET CLIENT REQUEST"){clientRepo.get()?.let{clientRepo.clear(it.requestId)};currentEditorId="";clientNotice="";editor?.setText("");renderStatus()}
        button("CLEAR LOGS"){AppEvents.clear();renderStatus()}
        content.addView(text("Communication logs",18f));logs=text("").apply{typeface=Typeface.MONOSPACE};content.addView(logs)
        button("CHANGE ROLE"){showHome()};renderStatus()
    }
    private fun renderStatus(){if(mode=="GATEWAY"){
        val c=coordinator?:return;val r=c.repository.get()
        status?.text="WebSocket: ${c.networkStatus}\nNFC: ${nfcStatus()}\nRequest: ${r?.requestId?:"—"}\nState: ${r?.state?:"IDLE"}\nTransfer progress: ${c.transferProgress}"
        requestPreview?.text=r?.requestText?:"—";responsePreview?.text=r?.responseText?:"—";logs?.text=AppEvents.snapshot("GATEWAY")
    }else if(mode=="CLIENT"){
        val r=clientRepo.get();val hce=packageManager.hasSystemFeature(PackageManager.FEATURE_NFC_HOST_CARD_EMULATION)
        status?.text="${nfcStatus()}\nHCE supported: ${if(hce)"Yes" else "No"}\nRequest: ${r?.requestId?:"—"}\n${if(r==null)"Waiting for incoming request" else if(r.responseText==null)"Request received. Edit and prepare response." else "Response ready. Bring the phones together again."}\nLast NFC event: ${AppEvents.latest("CLIENT")}${if(clientNotice.isNotEmpty())"\n$clientNotice" else ""}"
        requestPreview?.text=r?.requestText?:"—";if(r!=null&&currentEditorId!=r.requestId.toString()){currentEditorId=r.requestId.toString();editor?.setText(r.responseText?:r.requestText)}
        logs?.text=AppEvents.snapshot("CLIENT")
    }}
}
