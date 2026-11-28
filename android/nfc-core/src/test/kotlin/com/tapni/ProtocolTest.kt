package com.tapni

import com.tapni.protocol.*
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
}
