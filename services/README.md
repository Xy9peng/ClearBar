# 澄栏反馈服务

桌面客户端使用 HTTPS POST，Windows 地区为 `CN` 且构建时提供国内地址时走国内中继，其他情况沿用 [Apps Script](../docs/DESKTOP.md#接收反馈)。地区只在本机判断，不查询公网 IP。提交只走一条线路，回执丢失时不向第二个服务重发。

## 在国内服务器运行中继

1. 准备一个支持隐式 TLS 的 SMTP 发件账号、一个固定收件邮箱以及带有效证书的 HTTPS 域名。确认发信服务和收件邮箱均支持含编码开销的附件。手动添加的文件最多 20 份，处理后合计最多 16 MiB，诊断文件最多 36 KiB，独立计量。发信服务还可能有更低的限制。
2. 将本目录的源码、测试和两个 npm 清单一起复制到服务器。使用 Node.js 22 或更高版本，在此目录执行以下命令。测试使用回环 HTTP 和模拟邮件，不调用真实服务。

```sh
npm ci --omit=dev --ignore-scripts
npm test
```

3. 通过服务管理器向进程注入下表中的变量，使用低权限账号从此目录运行 `npm start`。凭据和私人地址只放在服务端。项目不会读取磁盘上的 .env 文件。

| 变量 | 用途 |
| --- | --- |
| `SMTP_HOST` | 发件服务器域名，连接 465 端口，验证 TLS 证书 |
| `SMTP_USER` | 登录账号 |
| `SMTP_PASSWORD` | 发件授权码或应用专用密码 |
| `SMTP_FROM` | 发件服务允许使用的一个邮箱地址 |
| `FEEDBACK_TO` | 固定的一个收件地址，可填私有 QQ 邮箱 |
| `PORT` | 可选，默认 8787，仅绑定 127.0.0.1 |

4. 在同机反向代理已有的 HTTPS 站点内加入以下 Nginx 配置。仅开放此接口，在网关限制来源频率和连接数。关闭请求正文、请求头及调试日志采集。客户端不会跟随此接口的重定向。

```nginx
location = /v1/feedback {
    client_max_body_size 24m;
    proxy_http_version 1.1;
    proxy_request_buffering off;
    proxy_next_upstream off;
    proxy_read_timeout 100s;
    proxy_send_timeout 100s;
    access_log off;
    proxy_pass http://127.0.0.1:8787;
}
```

5. 用隔离的测试邮箱验收后，在[渠道配置](../docs/RELEASE-CONFIG.md#可选的国内反馈服务)中填写自己的 `feedbackChinaUrl` 并重新构建客户端。国内服务尚未上线时省略该字段。海外服务使用同目录的 `Feedback.gs`，要在原部署上更新版本才能接受扩容后的文件。不要把服务器密钥传给客户端。

## 确认投递

- 仅处理带长度的 `application/x-www-form-urlencoded` 表单。正文、诊断和附件一次提交。文件使用固定名称。用户填写的邮箱仅用于回复，无法指定收件人。
- SMTP 接受收件地址和邮件后才返回 `ClearBar.OK` 或 `ClearBar.Files.OK`。这代表发信服务器已接受邮件，最终到箱、拒收和垃圾邮件分类仍需从邮箱侧核对。
- `Invalid` 表示格式或大小不符，`Busy` 表示提交过快或并发受限，`Failed` 表示服务未能确认发信成功。响应不返回用户内容或 SMTP 错误原文。超时后不要连续提交。
- 单进程最多同时处理 3 个请求，最多每分钟 6 次、每 24 小时 60 次发信尝试。相同内容成功后 5 分钟内复用回执。限流和去重只在进程内保存，重启即清空。建议单实例部署，反向代理另设限流。请求和附件仅在内存中处理，代理、SMTP 服务商和收件邮箱各自有独立的存储策略。
