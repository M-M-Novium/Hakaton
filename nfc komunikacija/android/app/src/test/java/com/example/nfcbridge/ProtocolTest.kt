package com.example.nfcbridge

import com.example.nfcbridge.client.ClientRecord
import com.example.nfcbridge.client.ClientStore
import com.example.nfcbridge.nfc.HceProtocolHandler
import com.example.nfcbridge.protocol.*
import org.junit.Assert.*
import org.junit.Test
import java.util.UUID

class ProtocolTest {
    @Test fun apduCodecAndSelect(){
        val s=ApduCodec.parseCommand(ApduCodec.select());assertEquals(0,s.cla);assertEquals(4,s.p1);assertArrayEquals(ApduProtocol.AID,s.data)
        val r=ApduCodec.parseResponse(ApduCodec.response(byteArrayOf(1,2)));assertEquals(0x9000,r.status);assertArrayEquals(byteArrayOf(1,2),r.data)
        try{ApduCodec.parseCommand(byteArrayOf(0,1,2,3,5,1));fail()}catch(_:IllegalArgumentException){}
    }
    @Test fun unicodeFragmentBoundariesAndChecksum(){
        val id=UUID.randomUUID();val original=("{\"text\":\"Ćao 🚀 Чачак\"}").toByteArray(Charsets.UTF_8)
        val (meta,parts)=MessageChunker(7).split(id,original);val decoded=TransferMetadata.decode(meta.encode());assertEquals(id,decoded.requestId)
        val re=MessageReassembler(decoded);parts.forEach{re.add(Fragment.decode(it.encode()))};assertArrayEquals(original,re.finish())
        val corrupt=MessageReassembler(decoded);parts.forEachIndexed{i,p->corrupt.add(if(i==0)p.copy(bytes=ByteArray(p.bytes.size)) else p)}
        try{corrupt.finish();fail()}catch(_:IllegalArgumentException){}
    }
    @Test fun missingDuplicateOrderAndLimits(){
        val id=UUID.randomUUID();val (m,p)=MessageChunker(5).split(id,ByteArray(12){it.toByte()});val re=MessageReassembler(m)
        try{re.add(p[1]);fail()}catch(_:IllegalArgumentException){}
        re.add(p[0]);try{re.add(p[0]);fail()}catch(_:IllegalArgumentException){}
        try{re.finish();fail()}catch(_:IllegalArgumentException){}
        try{MessageChunker().split(id,ByteArray(65537));fail()}catch(_:IllegalArgumentException){}
        try{MessageChunker().split(id,ByteArray(0));fail()}catch(_:IllegalArgumentException){}
    }
    private class MemoryStore:ClientStore {var record:ClientRecord?=null;override fun get()=record;override fun saveRequest(id:UUID,text:String){require(record==null||record!!.requestId==id);record=ClientRecord(id,text,null)};override fun prepareResponse(id:UUID,text:String){record=record!!.copy(responseText=text)};override fun clear(id:UUID){if(record?.requestId==id)record=null}}
    @Test fun simulatedTwoContactApduExchange(){
        val store=MemoryStore();val h=HceProtocolHandler(store,{it.startsWith("{")&&it.endsWith("}")});val id=UUID.randomUUID()
        fun call(ins:Int,data:ByteArray=byteArrayOf()):ByteArray{val r=ApduCodec.parseResponse(h.process(ApduCodec.command(ins,data)));assertEquals("INS $ins",0x9000,r.status);return r.data}
        assertEquals(0x9000,ApduCodec.parseResponse(h.process(ApduCodec.select())).status)
        assertEquals(0,call(ApduProtocol.GET_STATUS)[0].toInt())
        val payload="{\"message\":\"Ćao 🚀\"}".toByteArray();val (m,p)=MessageChunker(5).split(id,payload)
        call(ApduProtocol.BEGIN_REQUEST,m.encode());p.forEach{call(ApduProtocol.WRITE_CHUNK,it.encode())};call(ApduProtocol.COMMIT_REQUEST,ApduProtocol.uuidBytes(m.transferId));assertEquals(String(payload),store.record!!.requestText)
        h.deactivate();assertEquals(0x9000,ApduCodec.parseResponse(h.process(ApduCodec.select())).status)
        assertEquals(1,call(ApduProtocol.GET_STATUS)[0].toInt());store.prepareResponse(id,"{\"message\":\"zdravo\"}")
        h.deactivate();h.process(ApduCodec.select());assertEquals(2,call(ApduProtocol.GET_STATUS)[0].toInt())
        val info=TransferMetadata.decode(call(ApduProtocol.GET_RESPONSE_INFO));val re=MessageReassembler(info)
        for(i in 0 until info.totalChunks){val cmd=ApduProtocol.uuidBytes(info.transferId)+byteArrayOf((i ushr 8).toByte(),i.toByte());re.add(Fragment(info.transferId,i,call(ApduProtocol.READ_CHUNK,cmd)))}
        assertEquals("{\"message\":\"zdravo\"}",re.finish().toString(Charsets.UTF_8));call(ApduProtocol.ACK_RESPONSE,ApduProtocol.uuidBytes(id)+ApduProtocol.uuidBytes(info.transferId));assertNull(store.record)
    }
    @Test fun malformedAndUnsupportedApdus(){val h=HceProtocolHandler(MemoryStore(),{true});assertEquals(0x6700,ApduCodec.parseResponse(h.process(byteArrayOf(1,2))).status);h.process(ApduCodec.select());assertEquals(0x6D00,ApduCodec.parseResponse(h.process(ApduCodec.command(0x7F))).status);assertEquals(0x6E00,ApduCodec.parseResponse(h.process(ApduCodec.command(0x10,cla=0x81))).status)}
    @Test fun incompleteTransferIsNotCommittedAfterContactLoss(){
        val store=MemoryStore();val h=HceProtocolHandler(store,{true});val id=UUID.randomUUID();h.process(ApduCodec.select())
        val (meta,parts)=MessageChunker(3).split(id,"{\"x\":1}".toByteArray());assertEquals(0x9000,ApduCodec.parseResponse(h.process(ApduCodec.command(ApduProtocol.BEGIN_REQUEST,meta.encode()))).status)
        h.process(ApduCodec.command(ApduProtocol.WRITE_CHUNK,parts.first().encode()));h.deactivate();h.process(ApduCodec.select())
        assertNull(store.get());assertEquals(0,ApduCodec.parseResponse(h.process(ApduCodec.command(ApduProtocol.GET_STATUS))).data[0].toInt())
        assertEquals(0x6985,ApduCodec.parseResponse(h.process(ApduCodec.command(ApduProtocol.COMMIT_REQUEST,ApduProtocol.uuidBytes(meta.transferId)))).status)
    }
}
