package com.example.nfcbridge.nfc

import com.example.nfcbridge.client.ClientStore
import com.example.nfcbridge.protocol.*
import java.nio.ByteBuffer
import java.util.UUID

/** One APDU session. Committed request and prepared response live in ClientStore. */
class HceProtocolHandler(private val store:ClientStore,private val validJsonObject:(String)->Boolean,private val onEvent:(String)->Unit={}) {
    private var selected=false
    private var incoming:Pair<TransferMetadata,MessageReassembler>?=null
    private var outgoing:Pair<TransferMetadata,List<Fragment>>?=null
    fun deactivate(){selected=false;incoming=null;outgoing=null}
    fun process(raw:ByteArray):ByteArray {
        val cmd=try{ApduCodec.parseCommand(raw)}catch(_:Exception){return ApduCodec.response(status=ApduProtocol.WRONG_LENGTH)}
        if(cmd.cla==0 && cmd.ins==ApduProtocol.SELECT) {
            if(cmd.p1!=4||cmd.p2!=0||!cmd.data.contentEquals(ApduProtocol.AID))return ApduCodec.response(status=ApduProtocol.NOT_FOUND)
            selected=true;incoming=null;outgoing=null;onEvent("Application AID selected");return ApduCodec.response(byteArrayOf(ApduProtocol.VERSION.toByte()))
        }
        if(cmd.cla!=ApduProtocol.CLA)return ApduCodec.response(status=ApduProtocol.UNSUPPORTED_CLA)
        if(!selected)return ApduCodec.response(status=ApduProtocol.CONDITIONS)
        if(cmd.p1!=0||cmd.p2!=0||cmd.le!=null)return ApduCodec.response(status=ApduProtocol.WRONG_PARAMS)
        return try { dispatch(cmd) } catch(e:IllegalArgumentException){onEvent("APDU rejected: ${e.message}");ApduCodec.response(status=ApduProtocol.WRONG_PARAMS)} catch(e:IllegalStateException){onEvent("APDU rejected: ${e.message}");ApduCodec.response(status=ApduProtocol.CONDITIONS)} catch(e:Exception){onEvent("APDU internal error: ${e.message}");ApduCodec.response(status=ApduProtocol.INTERNAL_ERROR)}
    }
    private fun dispatch(c:Command):ByteArray {
        fun empty(){require(c.data.isEmpty())}
        return when(c.ins) {
            ApduProtocol.GET_CAPABILITIES->{empty();ApduCodec.response(ByteBuffer.allocate(7).put(ApduProtocol.VERSION.toByte()).putShort(ApduProtocol.CHUNK_SIZE.toShort()).putInt(ApduProtocol.MAX_PAYLOAD).array())}
            ApduProtocol.GET_STATUS->{empty();val record=store.get();val state=if(record==null)0 else if(record.responseText==null)1 else 2;ApduCodec.response(byteArrayOf(state.toByte())+(record?.let{ApduProtocol.uuidBytes(it.requestId)}?:ByteArray(16)))}
            ApduProtocol.BEGIN_REQUEST->{val m=TransferMetadata.decode(c.data);val old=store.get();check(old==null||old.requestId==m.requestId){"REQUEST_ALREADY_ACTIVE"};check(old?.responseText==null){"RESPONSE_READY"};incoming=m to MessageReassembler(m);onEvent("Receiving request ${m.requestId}: ${m.totalChunks} chunks");ApduCodec.response()}
            ApduProtocol.WRITE_CHUNK->{val fragment=Fragment.decode(c.data);val pair=incoming?:throw IllegalStateException("NO_TRANSFER");pair.second.add(fragment);onEvent("Request fragment ${pair.second.received}/${pair.first.totalChunks}");ApduCodec.response()}
            ApduProtocol.COMMIT_REQUEST->{require(c.data.size==16);val pair=incoming?:throw IllegalStateException("NO_TRANSFER");require(ApduProtocol.uuid(c.data)==pair.first.transferId);val bytes=pair.second.finish();val text=ApduProtocol.decodeUtf8(bytes);check(validJsonObject(text)){"INVALID_JSON"};store.saveRequest(pair.first.requestId,text);incoming=null;onEvent("Request checksum validated; waiting for user");ApduCodec.response()}
            ApduProtocol.GET_RESPONSE_INFO->{empty();val r=store.get()?:throw IllegalStateException("NO_REQUEST");val text=r.responseText?:throw IllegalStateException("RESPONSE_NOT_READY");val transfer=MessageChunker().split(r.requestId,text.toByteArray(Charsets.UTF_8));outgoing=transfer;onEvent("Returning response: ${transfer.first.totalChunks} chunks");ApduCodec.response(transfer.first.encode())}
            ApduProtocol.READ_CHUNK->{require(c.data.size==18);val pair=outgoing?:throw IllegalStateException("NO_RESPONSE_TRANSFER");val b=ByteBuffer.wrap(c.data);val id=ByteArray(16);b.get(id);require(ApduProtocol.uuid(id)==pair.first.transferId);val index=b.short.toInt() and 65535;require(index in pair.second.indices);onEvent("Response fragment ${index+1}/${pair.second.size}");ApduCodec.response(pair.second[index].bytes)}
            ApduProtocol.ACK_RESPONSE->{require(c.data.size==32);val id=ApduProtocol.uuid(c.data.copyOfRange(0,16));val transfer=ApduProtocol.uuid(c.data.copyOfRange(16,32));val pair=outgoing?:throw IllegalStateException("NO_RESPONSE_TRANSFER");require(id==pair.first.requestId&&transfer==pair.first.transferId);store.clear(id);outgoing=null;onEvent("Response acknowledged; client ready for next request");ApduCodec.response()}
            ApduProtocol.ABORT_TRANSFER->{empty();incoming=null;outgoing=null;onEvent("Transfer aborted");ApduCodec.response()}
            else->ApduCodec.response(status=ApduProtocol.UNSUPPORTED_INS)
        }
    }
}
