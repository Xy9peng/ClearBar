// 2026/12/31 09:40:00  Xy9peng  仅监听本机，公网 HTTPS 由反向代理终止。单实例限流，无表单落盘。
"use strict";
const http = require("node:http");
const {createHash} = require("node:crypto");
const {validFeedback,feedbackFiles,feedbackMail} = require("./Feedback.gs");

const maxBody = 64000 + Math.ceil(16 * 1024 * 1024 * 4 / 3) + 48 * 1024;
const blobs = {
    base64DecodeWebSafe: value => Buffer.from(value,"base64url"),
    base64EncodeWebSafe: hash => hash.toString("base64url"),
    DigestAlgorithm: {SHA_256:"sha256"},
    computeDigest: (method,bytes) => createHash(method).update(bytes).digest(),
    newBlob: (content,contentType,filename) => ({content,contentType,filename,
        getDataAsString: () => content.toString("utf8")})
};

// 只接受客户端定义的字段。忽略文件原名与本机路径，不允许设置收件人、发信人或任意邮件头。
function decode(raw) {
    if (!raw.length || raw.length>maxBody) return null;
    // 限制字段个数，避免在解码前展开大量空字段。最多 5 个正文项、计数、诊断和 20 对文件项。
    for(let i=raw.indexOf(38),n=1;i!==-1;i=raw.indexOf(38,i+1))if(++n>47)return null;
    const fields=Object.create(null);
    for (const [key,value] of new URLSearchParams(raw.toString("utf8"))) {
        if (!/^(?:kind|title|body|contact|version|diag|count|(?:type|file)(?:[0-9]|1[0-9]))$/.test(key) ||
            Object.hasOwn(fields,key)) return null;
        fields[key]=value;
    }
    if (!validFeedback(fields,{length:raw.length}) ||
        /[\x00-\x1f\x7f"'\\]/.test(fields.contact || "")) return null;
    const parts=feedbackFiles(fields,blobs);
    if (!parts) return null;
    const digest=createHash("sha256").update(JSON.stringify([
        fields.kind,fields.title,fields.body,fields.version,fields.contact || "",parts.digests
    ])).digest("hex");
    return {fields,parts,digest};
}

// 将服务端固定的 to、from 和 SMTP 发送函数绑定到同一实例。确认收件地址被接受后才返回成功。
function createRelay({to,from,send}) {
    if (![to,from].every(x=>typeof x==="string" && /^[a-zA-Z0-9_.+-]+@[a-zA-Z0-9.-]+\.[a-zA-Z]{2,}$/.test(x)))
        throw Error("Set one fixed sender and recipient");
    let active=0;
    const receipts=new Map(),pending=new Set(),submissions=[];
    const server=http.createServer(async (req,res)=>{
        const reply=(value,code=200)=>{
            res.writeHead(code,{"Content-Type":"text/plain; charset=utf-8","Cache-Control":"no-store","Connection":"close"});
            res.end(value);
        };
        if(req.url!=="/v1/feedback" || req.method!=="POST") return reply("Invalid",404);
        const size=Number(req.headers["content-length"]);
        if(!Number.isInteger(size) || size<1 || size>maxBody ||
            !/^application\/x-www-form-urlencoded(?:;\s*charset=utf-8)?$/i.test(req.headers["content-type"] || ""))
            return reply("Invalid",413);
        if(active>=3) return reply("Busy",429);
        active++;
        try {
            const bytes=Buffer.alloc(size);
            let offset=0;
            for await(const block of req) {
                if(offset+block.length>size)return reply("Invalid",413);
                block.copy(bytes,offset);
                offset+=block.length;
            }
            if(offset!==size)return reply("Invalid");
            const form=decode(bytes);
            if(!form)return reply("Invalid");
            const {digest,fields,parts}=form;
            const now=Date.now();
            for(const [key,expiry] of receipts)if(expiry<=now)receipts.delete(key);
            while(submissions.length && submissions[0]<=now-86400000)submissions.shift();
            const receipt=parts.files.length?"ClearBar.Files.OK":"ClearBar.OK";
            if(receipts.has(digest))return reply(receipt);
            if(pending.has(digest) || submissions.length>=60 || submissions.filter(t=>t>now-60000).length>=6)
                return reply("Busy");
            submissions.push(now);
            pending.add(digest);
            try {
                const date=new Date(now+8*3600000).toISOString().slice(0,19).replace("T"," ");
                const mail=feedbackMail(fields,parts,to,date);
                const result=await send({from,to,subject:mail.subject,text:mail.body,
                    replyTo:mail.replyTo?{address:mail.replyTo}:undefined,
                    attachments:parts.files.map(({content,filename,contentType})=>({content,filename,contentType})),
                    disableFileAccess:true,disableUrlAccess:true});
                if(!result || !result.accepted || !result.accepted.includes(to))return reply("Failed");
                receipts.set(digest,Date.now()+300000);
                return reply(receipt);
            } finally {pending.delete(digest);}
        } catch(error) {
            if(!res.headersSent && !res.destroyed)reply("Failed");
        } finally {active--;}
    });
    server.requestTimeout=90000;
    server.headersTimeout=10000;
    return server;
}

if(require.main===module) {
    const env=process.env;
    if(!env.SMTP_HOST || !env.SMTP_USER || !env.SMTP_PASSWORD)throw Error("Missing SMTP configuration");
    const smtp=require("nodemailer").createTransport({
        host:env.SMTP_HOST,port:465,secure:true,tls:{minVersion:"TLSv1.2",rejectUnauthorized:true},
        auth:{user:env.SMTP_USER,pass:env.SMTP_PASSWORD},connectionTimeout:10000,
        greetingTimeout:10000,socketTimeout:30000,disableFileAccess:true,disableUrlAccess:true
    });
    createRelay({from:env.SMTP_FROM,to:env.FEEDBACK_TO,send:mail=>smtp.sendMail(mail)})
        .listen(Number(env.PORT || 8787),"127.0.0.1");
}
module.exports={createRelay,decode};
