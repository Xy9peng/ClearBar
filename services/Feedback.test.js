// Run with node services/Feedback.test.js. No network, Apps Script credentials or real mail.
const assert = require("node:assert/strict");
const vm = require("node:vm");
const fs = require("node:fs");
const crypto = require("node:crypto");
const path = require("node:path");
const sent = [], entries = new Map(), properties = {};
const context = {
    Session: {getEffectiveUser: () => ({getEmail: () => "owner"})},
    ContentService: {createTextOutput: text => text},
    CacheService: {getScriptCache: () => ({get: k => entries.get(k), put: (k,v) => entries.set(k,v)})},
    PropertiesService: {getScriptProperties: () => ({
        getProperty: k => properties[k], setProperties: item => Object.assign(properties,item)
    })},
    LockService: {getScriptLock: () => ({tryLock: () => true,releaseLock: () => {}})},
    MailApp: {getRemainingDailyQuota: () => 100, sendEmail: mail => sent.push(mail)},
    Utilities: {
        DigestAlgorithm: {SHA_256:"sha256"}, Charset: {UTF_8:"utf8"},
        computeDigest: (algorithm,input) => crypto.createHash(algorithm).update(Buffer.from(input)).digest(),
        base64EncodeWebSafe: hash => hash.toString("base64url"),
        base64DecodeWebSafe: data => new Int8Array(Buffer.from(data,"base64url")),
        newBlob: (bytes,type,name) => ({bytes,type,name,getDataAsString: () => Buffer.from(bytes).toString()}),
        formatDate: () => "mock"
    }
};
vm.runInNewContext(fs.readFileSync(path.join(__dirname,"Feedback.gs"),"utf8"),context);
const basic = {kind:"0",title:"Test",body:"Example",contact:"",version:"1.0.20261224.08"};
function post(change) {
    const parameter = {...basic,...change};
    return context.doPost({parameter,postData:{length:new URLSearchParams(parameter).toString().length}});
}
const buffer = Buffer.from("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+jmJEAAAAASUVORK5CYII=","base64");
const encode = value => Buffer.from(value).toString("base64url");
const form = {kind:"files0",count:"2",type0:"png",file0:encode(buffer),type1:"txt",file1:encode("日志")};
assert.equal(post({}),"ClearBar.OK");
assert.equal(post(form),"ClearBar.Files.OK");
assert.equal(post(form),"ClearBar.Files.OK");
assert.equal(sent.length,2);
assert.equal(sent[0].attachments,undefined);
assert.equal(sent[1].attachments.length,2);
assert.equal(sent[1].attachments[0].name,"ClearBar-1.png");
assert.equal(sent[1].attachments[1].getDataAsString(),"日志");
assert.equal(sent[1].to,"owner");
assert.equal(post({...form,file1:encode("different")}),"ClearBar.Files.OK");
for (const change of [{kind:"0"},{count:"4"},{count:"0"},{count:"1"},{count:""},{type0:"exe"},
    {type0:"jpg"},{file0:"ZmFrZQ"},{file1:""},{file1:"A"},{file1:"AA"},{file1:"_w"},{file0:"a+b/"},
    {file1:"a".repeat(23*1024*1024)},{type2:"png"},{file2:"QQ"},{title:"invalid\nheader"}]) {
    assert.equal(post({...form,...change}),"Invalid");
}
assert.equal(sent.length,3);
const diag = encode("Windows 26200\n# Release 8100 000 Timeout");
const justLog = {kind:"files1",count:"0",diag};
assert.equal(post(justLog),"ClearBar.Files.OK");
assert.equal(sent[3].attachments.length,1);
assert.equal(sent[3].attachments[0].name,"ClearBar-Diagnostics.txt");
assert.equal(post({...form,count:"3",file2:encode("text"),type2:"txt",diag}),"ClearBar.Files.OK");
assert.equal(sent[4].attachments.length,4);
assert.equal(post({diag}),"Invalid");
assert.equal(post({...justLog,diag:encode("bad")}),"Invalid");
assert.equal(post({...justLog,diag:"A".repeat(49153)}),"Invalid");
const batch={kind:"files0",count:"20",diag};
for(let i=0;i<20;i++){batch["type"+i]="txt";batch["file"+i]=encode("example "+i);}
assert.equal(post(batch),"ClearBar.Files.OK");
assert.equal(sent[5].attachments.length,21);
assert.equal(post({...batch,count:"21",type20:"txt",file20:encode("extra")}),"Invalid");
assert.equal(post({...batch,count:"020"}),"Invalid");
entries.set("burst","6");
assert.equal(post({...form,title:"New"}),"Busy");
assert.equal(sent.length,6);
console.log("OK feedback: text, attachments, fixed recipient, no partial delivery, deduplication, limits and throttling");
