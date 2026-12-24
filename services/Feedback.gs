// 2026/12/24 10:16:40  Xy9peng  仅向部署者投递纯文本反馈，不接受任意收件人或附件。
/** 接收表单事件 e，校验并限制发信频率，返回不含个人信息的结果。 */
function doPost(e)
{
    const reply = value => ContentService.createTextOutput(value);
    const p = e && e.parameter;
    const groups = ["Bug", "建议", "疑问", "需求"];
    if (!p || !e.postData || e.postData.length > 40000 || !/^[0-3]$/.test(p.kind) ||
        !/^\d{1,5}\.\d{1,5}\.\d{8}\.\d{1,5}$/.test(p.version) ||
        !p.title || !p.title.trim() || p.title.length > 80 || /[\x00-\x1f\x7f]/.test(p.title) ||
        !p.body || !p.body.trim() || p.body.length > 3000 ||
        (p.contact && (p.contact.length > 150 || !/^[^\s@,;<>]+@[^\s@,;<>]+\.[^\s@,;<>]+$/.test(p.contact))))
    {
        return reply("Invalid");
    }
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
            JSON.stringify([p.kind,p.title,p.body,p.contact || "",p.version]), Utilities.Charset.UTF_8));
        if (cache.get(key))
        {
            return reply("ClearBar.OK");
        }
        if (count >= 60 || Number(cache.get("burst") || 0) >= 6 || MailApp.getRemainingDailyQuota() < 2)
        {
            return reply("Busy");
        }
        const label = groups[Number(p.kind)];
        const mail = {
            to: Session.getEffectiveUser().getEmail(),
            name: "澄栏 ClearBar",
            subject: "【澄栏 · " + label + "】" + p.title.trim() + "  ·  " + p.version,
            body: ["澄栏 ClearBar    /    " + label, "版本　" + p.version,
                "时间　" + Utilities.formatDate(date,"Asia/Shanghai","yyyy-MM-dd HH:mm:ss") + "（北京时间）",
                "回复　" + (p.contact || "未提供，勿直接回复"),
                "", "标题　" + p.title.trim(), "────────────────────────", p.body.trim(),
                "", "来自用户填写的表单。请谨慎对待其中的链接。"].join("\n")
        };
        if (p.contact)
        {
            mail.replyTo = p.contact;
        }
        MailApp.sendEmail(mail);
        store.setProperties({day:day,count:String(count + 1)});
        cache.put(key,"sent",300);
        cache.put("burst",String(Number(cache.get("burst") || 0) + 1),60);
        return reply("ClearBar.OK");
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
