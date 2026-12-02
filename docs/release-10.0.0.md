# 10.0.0 发布记录

2026-12-02 在 `main` 维护线上发布，两个包均来自提交 [`1184c4a7`](https://github.com/whynpc9/W.EntityFrameworkCore.Dameng/commit/1184c4a7af53af05c28959450e3dd6b70f34f124)。目标框架为 `net10.0`，EF Core Relational 依赖范围为 `[10.0.12,11.0.0)`。W 扩展包精确依赖基础包 `[10.0.0]` 和 W.DamengProvider `[0.3.2]`。

从 0.6.0 升级时，显式引用基础包及 W 扩展包的项目应同步更新到 10.0.0。EF 与两个 ADO.NET 驱动的版本约束沿用 0.6.0。

EF 关闭持锁连接时会先在原物理会话执行 `DBMS_LOCK.RELEASE`。同步和异步回归均验证了关闭后独立连接立即取得锁，以及旧句柄在原连接重开后保留新持有者的独占性。

| 公开包 | 标签 | NuGet.org 签名包 SHA-256 |
| --- | --- | --- |
| [W.EntityFrameworkCore.Dameng](https://www.nuget.org/packages/W.EntityFrameworkCore.Dameng/10.0.0) | [v10.0.0](https://github.com/whynpc9/W.EntityFrameworkCore.Dameng/releases/tag/v10.0.0) | `7ad6c2c30c54cd20d455f846f7be182f06bd7a039050e1079b853ac97d5d12a9` |
| [W.EntityFrameworkCore.Dameng.WDriver](https://www.nuget.org/packages/W.EntityFrameworkCore.Dameng.WDriver/10.0.0) | [wdriver-v10.0.0](https://github.com/whynpc9/W.EntityFrameworkCore.Dameng/releases/tag/wdriver-v10.0.0) | `07c9f97dc35379ba35f47b53909b6e94368b7b16087b4991f4eb97ea9bef375f` |

## 验收

| Release 通道 | 官方驱动 | W 驱动 |
| --- | ---: | ---: |
| 单元 | 1051/1051 | 187/187 |
| 离线夹具 | 46/46 | 60/60 |
| 实库功能 | 414/414 | 501/501 |
| 规范冒烟 | 4/4 | 4/4 |
| 管理员迁移 | 11/11 | 11/11 |

W 等待中取消用例使用临时授予普通测试账号的 `SELECT ON SYS.V$DBMS_LOCKS` 观测真实锁等待。该通道结束后已撤销授权，并验证普通账号再次查询被拒绝。规范通道是四项冒烟测试。

跨版本消费者分别使用两种驱动在 EF 10 建库对象并写入数据，保留原模型快照和迁移历史。切换至 EF 11 后，无模型改动检查通过，新增一项模型变更后生成并应用迁移，读回原数据及两条迁移记录，随后清理专用测试表。

公开发布后，独立 PackageReference 消费者通过 NuGet.org 安装并加载两个包。已验证包签名、还原缓存与下载包的字节一致性、包内 README、项目描述、来源提交、目标框架及依赖范围。跨版本数据库回归使用同一源码提交的本地候选包。
