// 回环 HTTP + 内存发件箱，测试期间不加载 SMTP 凭据或连接公网。
"use strict";
const assert=require("node:assert/strict");
const {once}=require("node:events");
const {createRelay,decode}=require("./relay.js");
const to="report@example.invalid",from="service@example.invalid",messages=[];
const packet={kind:"files0",title:"Test",body:"test",version:"1.0.20261230.22",contact:"",
    count:"20",diag:Buffer.from("Windows 26200\n").toString("base64url")};
for(let i=0;i<20;i++){
    packet["type"+i]="txt";
    packet["file"+i]=Buffer.from("file"+i).toString("base64url");
}
// 模拟 SMTP 回执延迟、客户端放弃等待及随后手动重试，不接触真实邮箱。
async function delayedReceipt(){
    let accept,entered,calls=0;
    const started=new Promise(resolve=>{entered=resolve;});
    const accepted=new Promise(resolve=>{accept=resolve;});
    const server=createRelay({to,from,send:async ()=>{
        calls++;
        entered();
        await accepted;
        return {accepted:[to]};
    }});
    server.listen(0,"127.0.0.1");
    await once(server,"listening");
    try{
        const url="http://127.0.0.1:"+server.address().port+"/v1/feedback";
        const send=async signal=>(await fetch(url,{method:"POST",body:new URLSearchParams(packet),signal})).text();
        const client=new AbortController();
        const first=send(client.signal);
        await Promise.race([started,first.then(()=>assert.fail("no SMTP call"))]);
        assert.equal(await send(),"Busy");
        client.abort();
        await assert.rejects(first,{name:"AbortError"});
        accept();
        assert.equal(await send(),"ClearBar.Files.OK");
        assert.equal(calls,1);
        console.log("OK CN relay: in-flight duplicate, lost receipt, manual retry, one mock submission");
    }finally{accept();server.close();}
}
async function test(){
    await delayedReceipt();
    const server=createRelay({to,from,send:async mail=>{
        messages.push(mail);
        if(mail.subject.includes("refused"))return {accepted:[]};
        if(mail.subject.includes("error"))throw Error("mock");
        return {accepted:[to]};
    }});
    server.listen(0,"127.0.0.1");
    await once(server,"listening");
    try{
        const url="http://127.0.0.1:"+server.address().port+"/v1/feedback";
        const send=async p=>(await fetch(url,{method:"POST",body:new URLSearchParams(p)})).text();
        assert.equal(await send(packet),"ClearBar.Files.OK");
        assert.equal(await send(packet),"ClearBar.Files.OK");
        assert.equal(messages.length,1);
        assert.equal(messages[0].attachments.length,21);
        assert.equal(messages[0].attachments[20].filename,"ClearBar-Diagnostics.txt");
        assert.equal(messages[0].to,to);
        assert.equal(messages[0].disableFileAccess && messages[0].disableUrlAccess,true);
        assert.equal(await send({...packet,count:"21",type20:"txt",file20:"YWJj"}),"Invalid");
        assert.equal(await send({...packet,to:"other@example.invalid"}),"Invalid");
        assert.equal(await send({...packet,title:"bad\r\nBcc: test"}),"Invalid");
        assert.equal(await send({...packet,diag:"ZmFrZQ"}),"Invalid");
        assert.equal(await send({...packet,contact:"new@example.invalid\n"}),"Invalid");
        assert.equal(decode(Buffer.from(new URLSearchParams(packet)+"&count=20")),null);
        assert.equal(await send({...packet,title:"refused"}),"Failed");
        assert.equal(await send({...packet,title:"error"}),"Failed");
        const text={kind:"0",title:"Subject",body:"Details",version:packet.version,contact:from};
        assert.equal(await send(text),"ClearBar.OK");
        assert.equal(await send({...text,kind:"files1",count:"0",diag:packet.diag}),"ClearBar.Files.OK");
        const big=Buffer.alloc(16*1024*1024,97).toString("base64url");
        assert.equal(await send({...text,kind:"files1",count:"1",type0:"txt",file0:big}),"ClearBar.Files.OK");
        assert.equal(await send({...text,kind:"files1",count:"2",type0:"txt",file0:big,type1:"txt",file1:"YQ"}),"Invalid");
        assert.equal(await send({...text,title:"rate"}),"Busy");
        assert.equal(messages.length,6);
        console.log("OK CN relay: fixed recipient, real HTTP, 16 MiB boundary, 20+diagnostics, duplicate, rejection, SMTP and quota");
    }finally{server.close();}
}
test().catch(error=>{console.error(error);process.exitCode=1;});
