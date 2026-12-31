// 仅向部署账号投递。旧客户端使用数字类别，附件协议单独确认，避免把部分投递当作成功。
function feedbackFiles(p, api = Utilities)
{
    const limit = 16 * 1024 * 1024;
    const files = [], digests = [];
    const count = /^files/.test(p.kind) ? Number(p.count) : 0;
    if (count === 0 && !/^files/.test(p.kind))
    {
        return Object.keys(p).some(k => /^(count|diag|type\d+|file\d+)$/.test(k)) ? null : {files, digests};
    }
    if (!/^(?:[0-9]|1[0-9]|20)$/.test(p.count) || (count === 0 && !p.diag) ||
        Object.keys(p).filter(k => /^(type|file)\d+$/.test(k)).length !== count * 2) return null;
    let remaining = limit;
    for (let i = 0; i < count; ++i)
    {
        const data = p["file" + i], type = p["type" + i];
        if (!data || data.length > Math.ceil(remaining * 4 / 3) || data.length % 4 === 1 ||
            !/^[A-Za-z0-9_-]+$/.test(data) || !/^(png|jpg|txt)$/.test(type)) return null;
        const bytes = api.base64DecodeWebSafe(data + "=".repeat((4 - data.length % 4) % 4));
        if (!bytes.length || (remaining -= bytes.length) < 0) return null;
        const matches = (at, signature) => signature.every((v, j) => (bytes[at + j] & 255) === v);
        if (type === "png" && (bytes.length < 45 ||
            !matches(0,[137,80,78,71,13,10,26,10,0,0,0,13,73,72,68,82]) ||
            !matches(bytes.length - 12,[0,0,0,0,73,69,78,68,174,66,96,130]))) return null;
        if (type === "jpg" && (bytes.length < 16 || !matches(0,[255,216,255]) ||
            !matches(bytes.length - 2,[255,217]))) return null;
        if (type === "txt" && bytes.indexOf(0) >= 0) return null;
        const mime = {png:"image/png",jpg:"image/jpeg",txt:"text/plain"}[type];
        const file = api.newBlob(bytes, mime, "ClearBar-" + (i + 1) + "." + type);
        if (type === "txt" && file.getDataAsString("UTF-8").includes("\uFFFD")) return null;
        files.push(file);
        digests.push(type + ":" + api.base64EncodeWebSafe(
            api.computeDigest(api.DigestAlgorithm.SHA_256, bytes)));
    }
    // 单独的固定名称和大小，不能挤占二十份用户附件的容量。
    if (p.diag !== undefined)
    {
        const data = p.diag;
        if (!data || data.length > 48 * 1024 || data.length % 4 === 1 ||
            !/^[A-Za-z0-9_-]+$/.test(data)) return null;
        const bytes = api.base64DecodeWebSafe(data + "=".repeat((4 - data.length % 4) % 4));
        if (!bytes.length || bytes.length > 36 * 1024 || bytes.indexOf(0) >= 0) return null;
        const file = api.newBlob(bytes, "text/plain", "ClearBar-Diagnostics.txt");
        const report = file.getDataAsString("UTF-8");
        if (!report.startsWith("Windows ") || report.includes("\uFFFD")) return null;
        files.push(file);
        digests.push("diag:" + api.base64EncodeWebSafe(
            api.computeDigest(api.DigestAlgorithm.SHA_256, bytes)));
    }
    return {files, digests};
}
// 国内中继和 Apps Script 共用请求格式、容量、标题和发件规则。
function validFeedback(p, postData)
{
    if (!p || !postData || !/^(files)?[0-3]$/.test(p.kind) ||
        postData.length > 64000 + (/^files/.test(p.kind) ? Math.ceil(16 * 1024 * 1024 * 4 / 3) + 48 * 1024 : 0) ||
        !/^\d{1,5}\.\d{1,5}\.\d{8}\.\d{1,5}$/.test(p.version) ||
        !p.title || !p.title.trim() || p.title.length > 80 || /[\x00-\x1f\x7f]/.test(p.title) ||
        !p.body || !p.body.trim() || p.body.length > 3000 ||
        (p.contact && (p.contact.length > 150 || !/^[^\s@,;<>]+@[^\s@,;<>]+\.[^\s@,;<>]+$/.test(p.contact))))
    {
        return false;
    }
    return true;
}

function feedbackMail(p, attachments, recipient, when)
{
    const groups = ["Bug", "建议", "疑问", "需求"];
    const label = groups[Number(p.kind.slice(-1))];
    const mail = {
        to: recipient,
        name: "澄栏 ClearBar",
        subject: "【澄栏 · " + label + "】" + p.title.trim() + "  ·  " + p.version,
        body: ["澄栏 ClearBar    /    " + label, "版本　" + p.version,
            "时间　" + when + "（北京时间）",
            "回复　" + (p.contact || "未提供，勿直接回复"),
            "", "标题　" + p.title.trim(), "────────────────────────", p.body.trim(),
            "", "来自用户填写的表单。请谨慎对待其中的链接和附件。"].join("\n")
    };
    if (p.contact)
    {
        mail.replyTo = p.contact;
    }
    if (attachments.files.length) mail.attachments = attachments.files;
    return mail;
}
/** 接收表单事件 e，校验并限制发信频率，返回不含个人信息的结果。 */
function doPost(e)
{
    const reply = value => ContentService.createTextOutput(value);
    const p = e && e.parameter;
    if (!validFeedback(p,e && e.postData)) return reply("Invalid");
    let attachments;
    try { attachments = feedbackFiles(p); }
    catch (error) { return reply("Invalid"); }
    if (!attachments) return reply("Invalid");
    const receipt = attachments.files.length ? "ClearBar.Files.OK" : "ClearBar.OK";
    const lock = LockService.getScriptLock();
    if (!lock.tryLock(3000))
    {
        return reply("Busy");
    }
    try
    {
        // 不记录表单原文。只留计数与短期去重摘要，避免重复点击耗尽发件配额。
        const store = PropertiesService.getScriptProperties();
        const cache = CacheService.getScriptCache();
        const date = new Date();
        const day = date.toISOString().slice(0,10);
        const count = store.getProperty("day") === day ? Number(store.getProperty("count") || 0) : 0;
        const key = Utilities.base64EncodeWebSafe(Utilities.computeDigest(Utilities.DigestAlgorithm.SHA_256,
            JSON.stringify([p.kind,p.title,p.body,p.contact || "",p.version,attachments.digests]), Utilities.Charset.UTF_8));
        if (cache.get(key))
        {
            return reply(receipt);
        }
        if (count >= 60 || Number(cache.get("burst") || 0) >= 6 || MailApp.getRemainingDailyQuota() < 2)
        {
            return reply("Busy");
        }
        const mail = feedbackMail(p, attachments, Session.getEffectiveUser().getEmail(),
            Utilities.formatDate(date,"Asia/Shanghai","yyyy-MM-dd HH:mm:ss"));
        MailApp.sendEmail(mail);
        store.setProperties({day:day,count:String(count + 1)});
        cache.put(key,"sent",300);
        cache.put("burst",String(Number(cache.get("burst") || 0) + 1),60);
        return reply(receipt);
    }
    catch (error)
    {
        return reply("Failed");
    }
    finally
    {
        lock.releaseLock();
    }
}

if (typeof module !== "undefined") module.exports = {feedbackFiles,validFeedback,feedbackMail};
