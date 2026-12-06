# PotatoVN 插件市场 API 文档

> 同步自 `Plugin.Web`（`server/marketApi.js`、`server/market.js`、`server/storage.js`、`server/community.js`、`server/avatars.js`、`server/compat.js`、`server/index.js`）。
> 用途：供 PotatoVN 客户端插件商店与后续社区/互动功能对接，取代旧 RepoFlow 接口（1+3N 请求）。

---

## 1. 公开市场 API（`/api/v1/market`）

### 1.1 概览

| 项 | 值 |
| --- | --- |
| 基础地址 | `https://plugin.potatovn.net/api/v1/market`（客户端在 `PluginMarketApi.OfficialBaseUrl` 硬编码官方站点根地址 `https://plugin.potatovn.net`，不支持自定义插件市场） |
| 鉴权 | 无。挂在 `express-session` 之前，只读、公开、不建 session/发 cookie；仅返回**已上架可见**的插件（`published = 1` 且同时存在插件信息修订与至少一个 `active` 版本） |
| 格式 | JSON，UTF-8；时间均为 ISO 8601 UTC（如 `2026-08-02T17:22:36.864Z`） |
| 缓存 | JSON 接口返回 `Cache-Control: public, max-age=60` 与弱 `ETag`，带 `If-None-Match` 返回 `304` |
| 压缩 | 反代（Caddy）支持 `zstd` / `gzip`；客户端需开启 `AutomaticDecompression = DecompressionMethods.All` 才会发送 `Accept-Encoding` |
| CORS | `Access-Control-Allow-Origin: *` |

**错误格式**（非 2xx/3xx）：

```json
{ "error": { "code": "not_found", "message": "Plugin not found" } }
```

| HTTP | `code` | 说明 |
| --- | --- | --- |
| `400` | `bad_request` | 参数不合法（如 `guids` 超过 100 个、`types` 为负数或非整数） |
| `404` | `not_found` | 插件不存在或已下架、版本不存在、图标不存在、路径错误 |
| `500` | `internal_error` | 服务端异常 |

---

### 1.2 数据模型

#### `MarketPlugin`

| 字段 | 类型 | 说明 |
| --- | --- | --- |
| `guid` | `string` | 插件 ID（小写 GUID），对应 `plugin-info.json` 的 `guid` 与客户端 `Info.Id`；所有接口按此定位，大小写不敏感 |
| `name` | `string` | 插件名 |
| `descriptionShort` | `string` | 简述（可能为空串） |
| `descriptionDetailed` | `string` | 详细描述（Markdown，可能为空串）。**仅在详情接口或列表带 `include=description` 时返回** |
| `iconUrl` | `string \| null` | 图标地址（§1.3.4），无图标时为 `null` |
| `developer` | `string \| null` | 开发者名 |
| `developerUrl` | `string \| null` | 开发者主页 |
| `projectUrl` | `string` | 有效项目页链接：若作者填写了 `project_url` 则返回该值，否则自动回退为 `storeUrl` |
| `customProjectUrl` | `string \| null` | 作者显式填写的项目地址；未填写时为 `null` |
| `storeUrl` | `string` | 插件网页商店详情页地址（`https://plugin.potatovn.net/plugins/{guid}`） |
| `types` | `int` | 类别位掩码，与客户端 `PluginType` 一致（§1.4） |
| `downloads` | `int` | 插件总下载量（`downloads_total`，含被隐藏/yank 版本）。**展示请直接使用此字段，不要累加 `versions`** |
| `likesCount` | `int` | 点赞数 |
| `bookmarksCount` | `int` | 收藏数 |
| `topicsCount` | `int` | 未删除的反馈/讨论帖总数 |
| `openTopicsCount` | `int` | 未删除且状态为 `open` 的反馈/讨论帖数量 |
| `createdAt` | `string \| null` | 首次上架时间（`published_at \|\| first_release \|\| created_at`） |
| `updatedAt` | `string \| null` | 最近更新时间（最新版本发布/上传时间与当前信息修订时间中的较晚值） |
| `versionCount` | `int` | 可见（`active`）版本数量 |
| `latestVersion` | `MarketVersion` | 最新可见版本（版本号最大的 `active` 版本） |
| `versions` | `MarketVersion[]` | 全部 `active` 版本，**按版本号降序排列**。**仅在详情接口或列表带 `include=versions` 时返回** |

#### `MarketVersion`

| 字段 | 类型 | 说明 |
| --- | --- | --- |
| `version` | `string` | 版本号（2–4 段非负整数、无前导零，如 `1.0`、`1.5.3`），可直接 `System.Version.Parse` |
| `releasedAt` | `string \| null` | 发布时间 |
| `size` | `int \| null` | 插件包字节数 |
| `sha256` | `string \| null` | 插件包 SHA-256（小写十六进制），下载后应校验 |
| `downloads` | `int` | 该版本下载量 |
| `changelog` | `string` | 更新说明（可能为空串） |
| `downloadUrl` | `string` | 下载地址（§1.3.3）。**长期有效，可持久化**；不要持久化其 302 跳转后的 R2 预签名地址 |

---

### 1.3 接口列表

#### 1.3.1 `GET /api/v1/market/plugins`（分页列表）

| 查询参数 | 默认值 | 说明 |
| --- | --- | --- |
| `page` | `1` | 页码，自动裁剪到 `[1, 100000]`；超出 `totalPages` 时 `items` 为空数组 |
| `pageSize` | `20` | 每页条数，自动裁剪到 `[1, 100]` |
| `sort` | `downloads` | `downloads`（总下载量）/ `likes`（点赞数）/ `updated`（`updatedAt`）/ `created`（`createdAt`）/ `name`；未知值回退为 `downloads` |
| `order` | 见说明 | `asc` / `desc`；`name` 默认 `asc`，其余默认 `desc`；同值按 `plugin_guid ASC` 保证翻页稳定 |
| `q` | — | 关键词（最多 100 字符），对 `name`、`description_short`、`developer` 做包含匹配 |
| `developer` | — | 开发者精准筛选（最多 100 字符），去首尾空白后大小写不敏感完全匹配 `developer` |
| `types` | — | 非负整数位掩码，匹配含有其中任一类别的插件（`(types & ?) != 0`）。**查全部分类不要传此参数**，`types=0` 返回空列表 |
| `guids` | — | 逗号分隔 GUID（最多 100 个，超限返回 400；空串返回空列表），大小写不敏感，仅返回仍上架可见的插件；适合批量检查已安装插件更新 |
| `include` | — | 逗号分隔：`description`（返回 `descriptionDetailed`）、`versions`（返回 `versions`）；未知项忽略 |

响应结构：

```json
{
  "page": 1,
  "pageSize": 100,
  "total": 30,
  "totalPages": 1,
  "items": [ /* MarketPlugin[] */ ]
}
```

#### 1.3.2 `GET /api/v1/market/plugins/{guid}`（插件详情）

返回单个 `MarketPlugin`，总是包含 `descriptionDetailed` 与 `versions`。插件不存在或未上架返回 `404`。

#### 1.3.3 `GET|HEAD /api/v1/market/plugins/{guid}/versions/{version}/download`（下载插件包）

- `version` 为精确版本字符串（须与 `MarketVersion.version` 完全一致，`1.0` 与 `1.0.0` 视为不同版本）或 `latest`。建议直接使用接口返回的 `downloadUrl`。
- **重定向模式（默认）**：返回 `302` 到 Cloudflare R2 私有桶预签名链接（有效期 **2 小时 / 7200s**，服务端进程内复用同一预签名链接 30 分钟以利于缓存），响应头带 `Cache-Control: private, max-age=300`、`X-Content-Type-Options: nosniff`。
  - `GET` 签 `presignGet`，`HEAD` 签 `presignHead`（两者跟随 302 均可正常访问 R2）。
  - 只应持久化 `downloadUrl`，**不可持久化跳转后的预签名 URL**。
- **代理模式（`downloadMode=proxy` 兜底）**：直接返回 `200` 流式包体（`Content-Type: application/zip`、`Content-Disposition: attachment; filename="plugin.pvnplugin.zip"`）。正常跟随重定向的客户端无需区分两种模式。
- **下载计数**：`GET` 计 1 次下载，`HEAD` 不计数；计数在内存聚合，每 30 秒及进程优雅退出时批量落库。
- **被隐藏（`yanked`）版本**：不会出现在 `versions` 中，`latest` 也不会指向它，但按具体版本号仍可下载，避免客户端待升级列表中已持久化的链接失效。
- 插件未上架/不存在或版本不存在返回 `404`。

#### 1.3.4 `GET|HEAD /api/v1/market/plugins/{guid}/icons/{name}`（插件图标）

- `name` 为 `{sha256前16位}.{ext}`（仅允许位图格式：`.png`/`.jpg`/`.jpeg`/`.webp`/`.gif`/`.ico`），内容不可变：同一 URL 内容永不变化，更换图标时 `iconUrl` 会变更。
- 重定向模式返回 `302`（`Cache-Control: public, max-age=1800`）；代理模式返回 `200`（`Cache-Control: public, max-age=31536000, immutable`）。附带 `X-Content-Type-Options: nosniff` 与沙箱 CSP。不计下载量。

---

### 1.4 `types` 位标志映射

| 位 | 值 | 客户端 `PluginType` |
| --- | --- | --- |
| `1 << 1` | `2` | `Official` |
| `1 << 2` | `4` | `Parser` |
| `1 << 3` | `8` | `Huge` |
| `1 << 4` | `16` | `Theme` |
| `1 << 5` | `32` | `View` |
| `1 << 6` | `64` | `Utility` |
| `1 << 7` | `128` | `Library` |

拆分沿用 `PluginTypeHelper.Separate(types)`。

---

## 2. 插件社区与互动 API（`/api/community`）

> 实现：`server/community.js`，挂在 `express-session` 之后。用于网页插件商店及后续客户端集成点赞、收藏、反馈讨论与附件功能。

### 2.1 鉴权、限流与错误格式

- **鉴权**（双通道，映射到同一条 `users` 记录的同一 `oidc_sub`）：
  1. **网页端 OIDC 会话 Cookie**：上游为 Gate.Server（`https://account.potatovn.net`，登录入口 `GET /api/auth/login?return_to=...`，当前用户 `GET /api/auth/me`，登出 `POST /api/auth/logout`）。当浏览器 Session 存在时优先沿用 Session。
  2. **桌面客户端 PotatoVN Bearer JWT**：在请求头携带 `Authorization: Bearer <PvnAccount.Token>`（仅官方 PotatoVN 服务器账号；严禁发送自定义同步服务器 Token）。
     - 服务端 `auth.attachBearerUser` **仅挂载**在 `/api/community` 与 `GET /api/auth/me`（最小权限，不开放 `/api/plugins/*`、`/api/users`、`/api/vibe` 等管理路由），且绝不向 `req.session` 写入数据，避免在 SQLite `sessions` 表生成会话行。
     - 校验上游优先级：`pvnAuth.userinfoUrl`（`PVN_BEARER_USERINFO_URL`）→ `oidcClient.issuer.metadata.userinfo_endpoint` → `${oidc.issuer}/userinfo`（Gate.Server 原生支持校验 PotatoVN JWT）→ `${pvnAuth.backendUrl}/user/me?withAvatar=true`（`PVN_BACKEND_URL`）。服务端按 `sha256(token)` 做并发去重与 60 秒内存缓存（受 JWT `exp` 裁剪，上限 2000 条），命中缓存后仍实时查库对齐最新角色与删号状态。
  - 只读接口免登录可访问已上架插件；携带有效会话/Bearer 时会额外返回当前用户的互动状态与操作权限，并允许插件作者/管理员查看未上架插件的社区数据。
  - 写接口均需认证（未认证/Token 无效返回 `401` 并附带 `WWW-Authenticate: Bearer error="invalid_token"`；上游校验不可用返回 `503`）；带跨站 `Origin` 头的写请求会被同源校验拦截返回 `403`（`POST /api/community/unsubscribe` 除外）。
  - 可选认证只读接口携带无效 Bearer 时：`GET /my-interactions` 返回 `401`（上游故障 `503`）以便客户端触发 `RefreshTokenAsync`；`summary` / `topics` / 帖子详情 / `attachments` 降级为匿名只读并附带响应头 `X-Auth-Error: invalid_token`（或 `auth_upstream_error`）。
- **错误格式**：与 `/api/v1/market` 不同，社区接口返回平铺字符串 `{ "error": "..." }`（HTTP `400`/`401`/`403`/`404`/`413`/`429`/`502`/`503`）。

### 2.2 互动、附件与讨论接口

| 方法与路径 | 鉴权 | 说明 |
| --- | --- | --- |
| `GET /api/community/my-interactions` | 可选 | 返回当前用户的 `{ likedGuids, bookmarkedGuids, emailNotifyCommunity }`；未登录返回空数组与 `emailNotifyCommunity: true` |
| `GET /api/community/plugins/{guid}/summary` | 可选 | 返回单插件社区摘要：`{ pluginGuid, ownerId, likesCount, bookmarksCount, topicsCount, openTopicsCount, liked, bookmarked, isPluginAuthor, isAdmin }` |
| `POST /api/community/plugins/{guid}/like` | 需登录 | 切换点赞状态，返回 `{ liked, likesCount }` |
| `POST /api/community/plugins/{guid}/bookmark` | 需登录 | 切换收藏状态，返回 `{ bookmarked, bookmarksCount }` |
| `POST /api/community/plugins/{guid}/attachments` | 需登录 | 上传反馈截图（`multipart/form-data`，字段名 `file`，仅允许魔数校验通过的 PNG/JPEG/WebP/GIF，上限 5 MiB，限流 20 次/小时/用户），返回 `201 { attachment: { id, filename, contentType, size, url, createdAt } }` |
| `GET /api/community/attachments/{id}` | 可选 | 读取截图附件（302 R2 预签名或代理流式输出）；所属帖子/回复已软删除或未上架插件无权查看时返回 `404` |
| `GET /api/community/plugins/{guid}/topics` | 可选 | 分页获取讨论帖列表。参数：`category`（`all`/`bug`/`feature`/`question`）、`status`（`all`/`open`/`resolved`/`closed`）、`q`（最多 100 字）、`page`（≥1）、`pageSize`（1–50，默认 20）。排序：`pinned DESC, last_activity_at DESC, created_at DESC`。返回 `{ page, pageSize, total, totalPages, counts: { total, open, resolved, closed }, items }` |
| `POST /api/community/plugins/{guid}/topics` | 需登录 | 发帖（限流 10 次/小时/用户）。JSON：`{ category?, title (1-120), body (1-10000), pluginVersion? (≤40), attachmentIds? (≤4) }`，返回 `201 { topic }` |
| `GET /api/community/topics/{id}` | 可选 | 帖子详情与全部未删除回复（按 `created_at ASC`），返回 `{ topic, replies, viewerMuted, viewerEmailNotifyCommunity }` |
| `PATCH /api/community/topics/{id}` | 需登录 | 更新帖子：作者/管理员可改 `title`/`body`/`category`/`pluginVersion`（锁帖时非管理员不可改）；作者/插件作者/管理员可改 `status`；插件作者/管理员可改 `pinned`；仅管理员可改 `locked`。返回 `{ topic }` |
| `DELETE /api/community/topics/{id}` | 需登录 | 软删除帖子（作者/插件作者/管理员；锁帖时仅插件作者/管理员），返回 `{ success: true }` |
| `POST /api/community/topics/{id}/replies` | 需登录 | 回复帖子（限流 6 次/分钟 且 50 次/小时/用户；锁帖时仅管理员可回）。JSON：`{ body (1-10000), attachmentIds? (≤4) }`，返回 `201 { reply }` |
| `PATCH /api/community/replies/{id}` | 需登录 | 编辑回复 `body`（1–10000，作者/管理员；锁帖时仅管理员），返回 `{ reply }` |
| `DELETE /api/community/replies/{id}` | 需登录 | 软删除回复（作者/插件作者/管理员；锁帖时仅插件作者/管理员），返回 `{ success: true }` |
| `POST /api/community/topics/{id}/mute` | 需登录 | 切换单帖邮件通知静音状态，返回 `{ muted }` |
| `GET\|PUT /api/community/notification-settings` | 需登录 | 读取/设置 `{ emailNotifyCommunity: bool }` |
| `GET\|POST /api/community/unsubscribe` | 签名 Token | 邮件通知退订确认页（`GET` 只渲染不改库）与 RFC 8058 一键退订/恢复（`POST`，`token` + `action=unsubscribe\|resubscribe`） |

`topic` / `reply` 中的 `author` 结构为 `{ id, username, avatar, role, isPluginAuthor }`，其中 `avatar` 通常指向公开头像路径 `/api/users/{userId}/avatar?v={hash}`（或空串）。

---

## 3. 关联公开接口与兼容层

- **公开用户头像**（`server/avatars.js`，挂在 session 之前，免登录不发 cookie）：
  - `GET /api/users/{userId}/avatar[?v={hash16}]`：从 R2 返回 OIDC 同步的用户头像（302 预签名或代理输出；带 `?v=` 时标记为 `immutable`）。
- **网页商店直达链接**：
  - 插件详情页：`https://plugin.potatovn.net/plugins/{guid}`
  - 指定讨论帖：`https://plugin.potatovn.net/plugins/{guid}?topic={topicId}`
- **Vibe 插件运行期报错匿名上报**（`server/vibeProxy.js`）：
  - `POST /api/vibe/plugins/{guidOrId}/runtime-errors`：免登录、豁免同源检查、按 IP 限流 30 次/分钟，用于试运行插件报错回传。
- **旧 RepoFlow 兼容层**（`https://plugin.api.potatovn.net/api/*`，`server/compat.js`）：
  - 仍保留给旧版客户端使用，底层由同一套 SQLite + R2 驱动（`/{ws}/repositories`、`/package/{ws}/{repo}/{doc|plugin}[/versions]`、`/universal/{ws}/{repo}/{doc|plugin}/{ver}/{file}`）；`plugin-info.json` 未填写 `project_url` 时同样会自动回填 `storeUrl`。新功能一律对接 `/api/v1/market` 与 `/api/community`。

---

## 4. PotatoVN 客户端当前接入状态

- 市场、门户身份与社区 API 模型及统一 Refit 接口位于 `GalgameManager/Helpers/API/Market/`（`IPluginMarketApi.cs`、`PluginMarketApi.cs`、`PluginMarketApiModels.cs`、`PluginCommunityApiModels.cs`）；客户端在 `PluginMarketApi.OfficialBaseUrl` 硬编码官方站点根地址 `https://plugin.potatovn.net`，由同一个 `IPluginMarketApi` 承载 `/api/v1/market/*`、`/api/auth/me` 与 `/api/community/*` 全部路由。
- 社区服务为单例 `IPluginCommunityService` / `PluginCommunityService`：仅在 `PvnServerType == OfficialServer` 且已登录 `PvnAccount` 时附加 `Authorization: Bearer <Token>`，遇 `401` 单飞调用 `IPvnService.RefreshTokenAsync()` 重试一次（含 multipart 截图上传缓冲重试），并通过 `PluginCommunityChanged` 事件将点赞/收藏/讨论变更同步回商店页。
- `GetStorePluginTask` 并行拉取市场全量插件与 `my-interactions`（拉取互动状态失败时静默降级不阻断商店加载）。
- `PluginStorePage` / `PluginStoreViewModel` 支持类别筛选、状态/「我的收藏」筛选、关键词搜索、开发者精准筛选及按下载量/点赞数/最近更新/上架时间/名称排序，卡片展示下载数、点赞数、讨论数与收藏星标；点击插件导航到独立详情页 `PluginStoreDetailPage` / `PluginStoreDetailViewModel`。
- `PluginStoreDetailPage` 原生集成版本选择与安装/排队升级、点赞/收藏、社区邮件通知开关、讨论帖分页筛选搜索、发帖/编辑/状态管理/置顶/锁定/删除、楼层回复增删改、截图附件上传（≤ 5 MiB、最多 4 张）与大图预览、单帖静音及点击开发者回跳商店页筛选。
