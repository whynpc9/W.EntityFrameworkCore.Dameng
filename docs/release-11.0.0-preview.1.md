# 11.0.0-preview.1 发布记录

2026-12-02 在 `release/ef11` 维护线上发布，两个包均来自提交 [`1e5747ff`](https://github.com/whynpc9/W.EntityFrameworkCore.Dameng/commit/1e5747ff1eae9a58ca7f32c9468de40f852685d8)。目标框架为 `net11.0`，EF Core Relational 依赖范围为 `[11.0.0,12.0.0)`。W 扩展包精确依赖基础包 `[11.0.0-preview.1]` 和 W.DamengProvider `[0.3.2]`。

此版本为提供程序预览版，使用 EF Core 11.0.0 正式包。适配沿用 t3/adapt-ef11-features 的实现，包括 FullJoin、受限排序键上的 MinByAsync / MaxByAsync、复杂属性键和索引。JSON 路径索引与嵌套键查询的边界见[兼容性矩阵](compatibility.md)。

EF 关闭持锁连接时会先在原物理会话执行 `DBMS_LOCK.RELEASE`。同步和异步回归均验证了关闭后独立连接立即取得锁，以及旧句柄在原连接重开后保留新持有者的独占性。

| 公开包 | 标签 | NuGet.org 签名包 SHA-256 |
| --- | --- | --- |
| [W.EntityFrameworkCore.Dameng](https://www.nuget.org/packages/W.EntityFrameworkCore.Dameng/11.0.0-preview.1) | [v11.0.0-preview.1](https://github.com/whynpc9/W.EntityFrameworkCore.Dameng/releases/tag/v11.0.0-preview.1) | `dfa547bf4bb2b5a04e8e3feecc54fbcf9c326d3f62c9c4ab9c88033216f1dfab` |
| [W.EntityFrameworkCore.Dameng.WDriver](https://www.nuget.org/packages/W.EntityFrameworkCore.Dameng.WDriver/11.0.0-preview.1) | [wdriver-v11.0.0-preview.1](https://github.com/whynpc9/W.EntityFrameworkCore.Dameng/releases/tag/wdriver-v11.0.0-preview.1) | `8299ea53226ae7cefeb044f40d6f47d0e9512e3518c9a3abea648e4bd299e465` |

## 验收

| Release 通道 | 官方驱动 | W 驱动 |
| --- | ---: | ---: |
| 单元 | 1051/1051 | 187/187 |
| 离线夹具 | 51/51 | 65/65 |
| 实库功能 | 420/420 | 507/507 |
| 规范冒烟 | 4/4 | 4/4 |
| 管理员迁移 | 11/11 | 11/11 |

W 等待中取消用例使用临时授予普通测试账号的 `SELECT ON SYS.V$DBMS_LOCKS` 观测真实锁等待。该通道结束后已撤销授权，并验证普通账号再次查询被拒绝。规范通道是四项冒烟测试。

跨版本消费者分别使用两种驱动在 EF 10 建库对象并写入数据，保留原模型快照和迁移历史。切换至 EF 11 后，无模型改动检查通过，新增一项模型变更后生成并应用迁移，读回原数据及两条迁移记录，随后清理专用测试表。

公开发布后，独立 PackageReference 消费者通过 NuGet.org 安装并加载两个包。已验证包签名、还原缓存与下载包的字节一致性、包内 README、项目描述、来源提交、目标框架及依赖范围。跨版本数据库回归使用同一源码提交的本地候选包。
