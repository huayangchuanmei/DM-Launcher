# 设计 → 软件逐页对照表

设计母版与状态按原图整理；“待还原”表示尚未通过同尺寸截图对照，不表示功能已完成。

|编号|模块|页面 / 状态|采用版本|界面还原|
|---|---|---|---|---|
|01|实例与安装|[导入游戏与整合包](../reviewed/01.png)|当前参考|导入页面初稿；复制导入及冲突状态待还原|
|02|联机与房间|[创建房间前置检查](../reviewed/02.png)|当前参考|[首轮截图对照](verification/lan-room-preflight-step1.html)：双栏布局与本机端口预检已接入，密码和跨地区待接入，未1:1验收|
|03|联机与房间|[联机大厅与密码验证](../reviewed/03.png)|当前参考|[首轮截图对照](verification/lan-room-lobby-step1.html)：支持公开局域网房间列表、按号查找和最近记录。列表卡片会核对原房间会话，房间号换绑时提示刷新。私密验证与跨网络待接入|
|04|实例与安装|[整合包导入确认](../reviewed/04-modpack-import.png)|当前参考|[首轮截图对照](verification/lan-host-share-states-step1.html#pack)：归档清单及目标目录只读检查，下载、依赖解析和安装待接入，未1:1验收|
|05|联机与房间|[发布后的房主视图](../reviewed/05-host-room.png)|当前参考|[首轮截图对照](verification/published-lan-room-step1.html)：发布状态、邀请、房间信息与停止分享已接入；访客状态及房间设置待接入，未1:1验收|
|06|联机与房间|[访客环境差异确认](../reviewed/06-guest-environment.png)|当前参考|[首轮截图对照](verification/guest-environment-step1.html)与[模组差异实测](verification/layout-RoomModDifferences.png)：按文件指纹列出模组差异，实际 Java 可在环境准备页检测|
|07|联机与房间|[重复续图 · 下载与校验（不作为后续进度）](../reviewed/07-download-verification.png)|历史旧稿|不纳入当前实现|
|08|联机与房间|[重复续图 · 建立连接（不作为后续进度）](../reviewed/08-connecting.png)|历史旧稿|不纳入当前实现|
|09|联机与房间|[重复续图 · 等待游戏确认（不作为后续进度）](../reviewed/09-waiting-game.png)|历史旧稿|不纳入当前实现|
|10|联机与房间|[原对话 · 环境准备](../reviewed/10-original-preparation.png)|当前参考|[环境准备截图](verification/layout-RoomJoinPreparation.png)：支持下载并校验客户端、游戏资源、Windows 运行库、Fabric、Java 和 Modrinth 模组。其他加载器和游戏启动待接入|
|11|联机与房间|[原对话 · 网络连接](../reviewed/11-original-connection.png)|当前参考|[截图复验](verification/room-join-stages-step2.html#network)：复验分栏与端口检测结果；跨地区直连和中继待接入|
|12|联机与房间|[原对话 · 游戏确认](../reviewed/12-original-game-confirmation.png)|当前参考|[截图复验](verification/room-join-stages-step2.html#confirm)：复验游戏确认、复制地址与返回重测；自动入房待接入|
|13|联机与房间|[原对话 · 访客详情与离开确认](../reviewed/13-original-leave-room.png)|当前参考|[首轮截图对照](verification/lan-guest-leave-step1.html)：访客可从详情直接检测连接，离开确认与最近房间保存已接入；游戏内成员和断开待接入|
|14|联机与房间|[离开后 · 最近房间](../reviewed/14-recent-after-leave.png)|当前参考|[首轮截图对照](verification/lan-recent-rooms-step1.html)：确认离开后保存本机记录、重启恢复和重新查找；查询失败与删除记录状态分别见15–16号，未1:1验收|
|15|联机与房间|[最近房间 · 查询未找到](../reviewed/15-recent-room-unavailable.png)|当前参考|[首轮截图对照](verification/lan-recent-unavailable-step1.html)：原行显示失败原因，支持展开、收起和重新查询；移除记录见16号，未1:1验收|
|16|联机与房间|[最近房间 · 移除记录确认](../reviewed/16-remove-history-confirmation.png)|当前参考|[首轮截图对照](verification/lan-recent-remove-step1.html)：确认、取消与单条记录保存已接入，未1:1验收|
|17|联机与房间|[房主 · 成员管理](../reviewed/17-host-members.png)|当前参考|[首轮截图对照](verification/room-management-step1.html#members)：本机房主与独立标注的访客预览，真实成员查询待接入|
|18|联机与房间|[房主 · 邀请朋友](../reviewed/18-host-invitation.png)|当前参考|[首轮截图对照](verification/lan-host-share-states-step1.html)：公开局域网邀请页与复制入口，未1:1验收|
|19|联机与房间|[房主 · 关闭房间确认](../reviewed/19-host-close-confirmation.png)|当前参考|[首轮截图对照](verification/lan-host-share-states-step1.html)：停止房间号分享的确认和取消，游戏连接由 Minecraft 管理，未1:1验收|
|20|联机与房间|[房主 · 移出成员确认](../reviewed/20-remove-member-confirmation.png)|当前参考|[首轮截图对照](verification/room-management-step1.html#remove)：移出确认预览，实际成员操作待接入|
|21|联机与房间|[房主 · 房间设置](../reviewed/21-host-room-settings.png)|当前参考|[首轮截图对照](verification/room-management-step1.html#settings)：显示当前发布配置，在线修改待接入|
|22|联机与房间|[房主 · 房间关闭结果](../reviewed/22-host-room-closed.png)|当前参考|[首轮截图对照](verification/lan-host-share-states-step1.html)：重新发布保留原房名、端口和分享来源，原实例不可用时要求重新选择，再检测端口|
|23|联机与房间|[房主 · 更改密码确认](../reviewed/23-change-room-password.png)|当前参考|[首轮截图对照](verification/room-management-step1.html#password)：密码确认预览，真实密码验证待接入|
|24|联机与房间|[访客 · 被移出房间](../reviewed/24-guest-removed.png)|当前参考|[首轮截图对照](verification/room-management-step1.html#removed)：访客结果预览，实际事件待接入|
|25|资源与下载|[资源 · 详情与版本选择](../reviewed/25-resource-versions.png)|当前参考|[真实安装截图](verification/layout-ModrinthInstalledResource.png)：Modrinth 版本页支持下载校验；无必需依赖与不兼容声明的主文件可安装到选定的兼容实例，当前支持 Mod 和资源包|
|26|资源与下载|[资源 · 安装依赖确认](../reviewed/26-resource-install-confirmation.png)|当前参考|[指定依赖安装](verification/layout-ModrinthDependencyInstalled.png)：下载并校验缺失的指定依赖；无进一步必需依赖或不兼容声明的文件可安装到核对实例。多层解析和主文件联动待接入|
|27|资源与下载|[下载中心](../reviewed/27-download-center.png)|当前参考|[首轮截图对照](verification/account-download-step1.html#downloads)：分类与真实空队列、设置入口，任务服务待接入，未1:1验收|
|28|实例与安装|[本地模组管理](../reviewed/28-local-mods.png)|当前参考|模组页首轮：只读本地文件列表/搜索/筛选；启停导入待接入，未1:1验收|
|29|实例与安装|[世界与备份](../reviewed/29-world-backups.png)|当前参考|世界页首轮：只读存档目录/缩略图/选择详情；备份恢复未接入，未1:1验收|
|30|实例与安装|[本地资源包与排序](../reviewed/30-resource-pack-order.png)|当前参考|资源包页首轮：候选文件读取/顺序草稿；未读写游戏启用配置，未1:1验收|
|31|实例与安装|[本地光影管理](../reviewed/31-local-shaders.png)|当前参考|光影页首轮：候选读取/搜索/支持状态区域；兼容与启用未接入，未1:1验收|
|32|实例与安装|[世界数据包管理](../reviewed/32-world-datapacks.png)|当前参考|世界数据包页首轮：世界绑定/候选读取/返回与隔离；启停备份应用未接入，未1:1验收|
|33|实例与安装|[恢复世界备份确认](../reviewed/33-restore-backup-confirmation.png)|当前参考|[首轮截图对照](verification/resource-world-step1.html#restore)：所选世界和恢复风险提示，真实备份与恢复待接入|
|34|账号与身份|[账号与游戏身份](../reviewed/34-account-overview.png)|当前参考|[首轮截图对照](verification/account-download-step1.html#overview)：未登录概览和本地身份入口，未1:1验收|
|35|账号与身份|[等待浏览器授权](../reviewed/35-account-browser-authorization.png)|当前参考|[首轮截图对照](verification/account-download-step1.html#authorization)：授权界面预览，真实 OAuth 待接入|
|36|账号与身份|[未检测到游戏资格](../reviewed/36-account-entitlement-missing.png)|当前参考|[首轮截图对照](verification/account-download-step1.html#entitlement)：资格缺失界面预览，真实账号查询待接入|
|37|游戏与Java设置|[游戏设置](../reviewed/37-game-settings.png)|当前参考|全局游戏设置首轮：目录/内存/Java/窗口/行为预览；未持久化应用，未1:1验收|
|38|游戏与Java设置|[Java 自动管理](../reviewed/38-java-auto-management.png)|当前参考|Java自动管理首轮：实例选择/自动开关预览；检测安装未接入，未1:1验收|
|39|游戏与Java设置|[Java 手动指定与不兼容提示](../reviewed/39-java-manual-override.png)|当前参考|Java手动指定首轮：路径/模式/恢复/取消预览；校验保存未接入，未1:1验收|
|40|网络与存储|[网络设置](../reviewed/40-network-settings.png)|当前参考|网络设置首轮：三模式选择/放弃预览；保存探测组网未接入，未1:1验收|
|41|网络与存储|[联机组件与安装前确认](../reviewed/41-network-component.png)|当前参考|联机组件首轮：状态/安装前信息/缺项反馈/返回；检测安装未接入，未1:1验收|
|42|网络与存储|[连接诊断 · 中继示例](../reviewed/42-connection-diagnostics.png)|当前参考|连接诊断首轮：未知状态/报告结构预览/返回；真实探测日志导出未接入，未1:1验收|
|43|网络与存储|[存储占用总览](../reviewed/43-storage-overview.png)|当前参考|存储总览首轮：数据目录/未知分类/维护说明；统计迁移清理未接入，未1:1验收|
|44-v2|网络与存储|[迁移确认 · 修正版](../reviewed/44-storage-migration-confirmation-v2.png)|当前参考|迁移确认首轮：来源/目标草稿/未知预检/取消；复制校验切换未接入，未1:1验收|
|44|网络与存储|[44-storage-migration-confirmation.png](../reviewed/44-storage-migration-confirmation.png)|历史旧稿|不纳入当前实现|
|45|网络与存储|[迁移校验进度](../reviewed/45-storage-migration-verification.png)|当前参考|迁移进度首轮：三阶段/零进度/详情/返回草稿；真实任务未接入，未1:1验收|
|46|网络与存储|[缓存清理确认](../reviewed/46-storage-cache-cleanup.png)|当前参考|缓存清理首轮：分类草稿/全选清空/返回；扫描占用检测删除未接入，未1:1验收|
|47|诊断与维护|[诊断与日志](../reviewed/47-diagnostic-logs.png)|当前参考|诊断日志首轮：空态/筛选草稿/连接诊断入口；读取脱敏导出未接入，未1:1验收|
|48|诊断与维护|[游戏异常退出与排查](../reviewed/48-crash-details.png)|当前参考|异常退出排查首轮：实例/未知线索/建议/返回；记录解析分析导出未接入，未1:1验收|
|49|诊断与维护|[维护与更新](../reviewed/49-maintenance-updates.png)|当前参考|维护更新首轮：未知版本状态/组件导航/返回；更新配置检查修复未接入，未1:1验收|
|50-v2|实例与安装|[安装向导 · 确认安装](../reviewed/50-install-confirmation-v2.png)|当前参考|安装确认首轮：草稿汇总/安装禁用；下载校验安装未接入，未1:1验收|
|50|实例与安装|[50-install-confirmation](../reviewed/50-install-confirmation.png)|历史旧稿|不纳入当前实现|
|51|实例与安装|[整合包识别失败](../reviewed/51-import-failed.png)|当前参考|导入识别首轮：ZIP清单只读/错误详情；协议依赖安装未接入，未1:1验收|
|52|实例与安装|[导入目标目录冲突](../reviewed/52-import-directory-conflict.png)|当前参考|目录冲突首轮：只读空目录/包含检查/建议路径；写权限复制安装未接入，未1:1验收|
|53-v2|实例与安装|[安装向导 · 选择版本](../reviewed/53-install-version-selection-v2.png)|当前参考|安装版本首轮：示例筛选选择/两入口；真实清单未获取，未1:1验收|
|53|实例与安装|[53-install-version-selection](../reviewed/53-install-version-selection.png)|历史旧稿|不纳入当前实现|
|54-v2|实例与安装|[安装向导 · Fabric选择示例](../reviewed/54-install-loader-selection-v2.png)|当前参考|Fabric详情首轮：显式版本选择/返回保持/切换清空；真实清单兼容未接入，未1:1验收|
|54|实例与安装|[54-install-loader-selection](../reviewed/54-install-loader-selection.png)|历史旧稿|不纳入当前实现|
|55-v2|实例与安装|[安装向导 · 实例配置](../reviewed/55-install-instance-configuration-v2.png)|当前参考|实例配置首轮：名称目录内存草稿/前后保留；真实校验未接入，未1:1验收|
|55|实例与安装|[55-install-instance-configuration](../reviewed/55-install-instance-configuration.png)|历史旧稿|不纳入当前实现|
|56-v2|实例与安装|[安装向导 · 加载器与可选组件](../reviewed/56-install-components-v2.png)|当前参考|组件选择首轮：互斥草稿/Fabric显式版本入口；真实兼容未接入，未1:1验收|
|56|实例与安装|[56-install-components](../reviewed/56-install-components.png)|历史旧稿|不纳入当前实现|
|57|外观与启动器|[外观 · 主题与首页预览](../reviewed/57-appearance-themes.png)|当前参考|主题颜色首轮：八预设/HEX/效果局部预览/重置；全局主题保存未接入，未1:1验收|
|58|外观与启动器|[外观 · 背景与可读性](../reviewed/58-appearance-background.png)|当前参考|背景可读性首轮：类型/效果局部预览/选图草稿与图片保存；效果持久化未接入，未1:1验收|
|59|首页与首次使用|[首次配置引导](../reviewed/59-first-run-setup.png)|当前参考|存储卡、目录只读检查及后续引导已接入；实际数据目录沿用当前配置，未1:1验收|
|60|首页与首次使用|[离线首页与局域网入口](../reviewed/60-home-offline.png)|当前参考|离线首页与联机大厅接入 Java 版 IPv4 广播扫描、端口检测和复制地址；自动入房待接入，未1:1验收|
|61|首页与首次使用|[无实例与无历史房间空态](../reviewed/61-home-empty.png)|当前参考|空态首轮还原，已保存1120×760渲染图，尚未通过1:1验收|
|62|资源与下载|[资源搜索无结果](../reviewed/62-resources-no-results.png)|当前参考|[真实搜索结果](verification/layout-ModrinthResourceResults.png)：Modrinth 搜索已验证。CurseForge 独立查询服务与玩家端适配已实现，待有效密钥实测和配置公网地址|
|63|账号与身份|[账号会话过期](../reviewed/63-account-session-expired.png)|当前参考|账号会话首轮：未登录/过期测试布局/入口；OAuth会话资格查询未接入，未1:1验收|
|64|账号与身份|[多人权限受限](../reviewed/64-account-multiplayer-restricted.png)|当前参考|多人权限首轮：未知/受限测试布局/往返；真实权限查询未接入，未1:1验收|
|65|游戏与Java设置|[全局启动设置与隔离策略](../reviewed/65-global-launch-settings.png)|当前参考|全局启动首轮：默认值草稿/窗口联动/实例入口；持久化与启动未接入，未1:1验收|
|66|游戏与Java设置|[内存分配与启动前检查](../reviewed/66-memory-allocation.png)|当前参考|内存首轮：自动手动/滑块/未知容量/标签草稿；检测分配应用未接入，未1:1验收|
|67|账号与身份|[本地身份与皮肤设置](../reviewed/67-local-skin-settings.png)|当前参考|皮肤首轮：入口/PNG纹理预览；3D身份保存游戏应用未接入，未1:1验收|
|68|游戏与Java设置|[高级启动参数与启动前任务](../reviewed/68-advanced-launch-arguments.png)|当前参考|高级参数首轮：编辑草稿/任务区域；解析任务执行保存未接入，未1:1验收|
|69|游戏与Java设置|[Java与运行时兼容选项](../reviewed/69-runtime-compatibility-options.png)|当前参考|运行时兼容首轮：策略草稿与恢复自动，检测应用保存待接入|
|70|外观与启动器|[下载源、并发与速度限制](../reviewed/70-download-preferences.png)|当前参考|下载偏好首轮：来源、并发与限速草稿，下载执行和保存待接入|
|71|外观与启动器|[社区资源与游戏辅助偏好](../reviewed/71-resource-preferences.png)|当前参考|资源与辅助偏好首轮：来源、显示与游戏辅助草稿，保存应用待接入|
|72|外观与启动器|[启动器更新、公告与缓存偏好](../reviewed/72-launcher-preferences.png)|当前参考|启动器偏好首轮：更新、公告和缓存位置草稿，保存与应用待接入|
|73|实例与安装|[实例独立设置与继承关系](../reviewed/73-instance-setting-overrides.png)|当前参考|实例设置首轮：继承/覆盖预览/恢复/取消；持久化与启动应用未接入，未1:1验收|
|74|首页与首次使用|[首页 · 推荐轮播与缩略图](../reviewed/74-home-carousel.png)|当前参考|玩家端只读展示参考，当前使用静态首页，公开内容源待接入|
|75|首页与首次使用|[首页轮播管理 · 最多10张](../reviewed/75-carousel-management.png)|当前参考|独立运营工具范围，历史界面见[内部原型截图](verification/carousel-management-step1.html)|
|76|首页与首次使用|[编辑轮播图片与独立链接](../reviewed/76-carousel-item-editor.png)|当前参考|独立运营工具范围，历史界面见[内部原型截图](verification/carousel-item-editor-step1.html)|
|77|首页与首次使用|[轮播保存失败与保留草稿](../reviewed/77-carousel-save-failed.png)|当前参考|独立运营工具范围，随发布流程接入|
|78|首页与首次使用|[首次配置 · 选择游戏来源](../reviewed/78-first-run-game-source.png)|当前参考|[首轮截图对照](verification/setup-and-task-step1.html#source)：三种来源选择和返回保留，未1:1验收|
|79|首页与首次使用|[首次配置 · 完成与下一步](../reviewed/79-first-run-finished.png)|当前参考|[首轮截图对照](verification/setup-and-task-step1.html#finish)：完成摘要及首页、安装、导入入口，未1:1验收|
|80|游戏与Java设置|[启动前任务配置与失败策略](../reviewed/80-before-launch-task-config.png)|当前参考|[首轮截图对照](verification/setup-and-task-step1.html#task)：任务草稿、失败策略、路径与等待上限检查；执行和持久化待接入，未1:1验收|
|H0|首页与首次使用|[首页全景与三面板 · 已确认母版](../home-approved-reference.png)|视觉母版|已按原图复验三卡比例、错位及深蓝磨砂；保留真实业务状态，待最终视觉验收|
|H1|首页与首次使用|[首页账号登录补充](../home-account-login-concept.png)|补充参考|待还原与截图对照|
|M0|实例与安装|[精修实例与联机 · 内页母版](../exec-33f67037-ce72-4fcf-b40c-0c1c08db39a8.png)|视觉母版|已复验内页顶栏、选中导航及侧栏底色；实例概览和联机大厅保留实际业务状态，待最终视觉验收|
|M1|资源与下载|[资源中心 · 精修列表](../exec-1721edf7-403b-4645-be53-242a55c660ef.png)|补充参考|待还原与截图对照|
|M2|联机与房间|[房间详情 · 精修布局](../exec-ac6ddd85-c2b7-4b64-a6bc-263a541f25a7.png)|补充参考|待还原与截图对照|
|M3|外观与启动器|[下载与外观 · 精修布局](../exec-d5f71822-71c7-40af-819e-b6c25c3821e4.png)|补充参考|待还原与截图对照|
|M4|资源与下载|[资源详情与数据包管理](../exec-4ebd8534-e51a-4c7c-8f0e-04638a31363a.png)|补充参考|待还原与截图对照|
|M5|账号与身份|[账号管理 · 精修布局](../exec-ae41f8c4-705b-44a9-bad2-a0a4918a2489.png)|补充参考|待还原与截图对照|
|A1|网络与存储|[Java与网络 · 早期探索](../exec-91b52044-ff97-4f69-a575-d29014f770a7.png)|历史旧稿|不纳入当前实现|
|A2|其他|[资源下载外观账号 · 早期总览](../exec-7b4222e3-0a37-42ea-8e64-12216ed7532f.png)|历史旧稿|不纳入当前实现|
|A3|其他|[资源与设置 · 二级页总览](../exec-b90b2a8e-4ea1-4482-91c4-24912361ce53.png)|历史旧稿|不纳入当前实现|
|A4|其他|[启动与联机 · 早期总览](../exec-df4b80a0-edb0-4ed2-a20f-28bf1d0033dc.png)|历史旧稿|不纳入当前实现|
|A5|其他|[通用弹窗 · 早期总览](../exec-fd17b1d9-66ac-4278-b060-e0d679701ef5.png)|历史旧稿|不纳入当前实现|
|C01|早期覆盖总览|[01-settings](../complete/01-settings.png)|历史旧稿|不纳入当前实现|
|C02|早期覆盖总览|[02-install](../complete/02-install.png)|历史旧稿|不纳入当前实现|
|C03|早期覆盖总览|[03-local](../complete/03-local.png)|历史旧稿|不纳入当前实现|
|C04|早期覆盖总览|[04-resources](../complete/04-resources.png)|历史旧稿|不纳入当前实现|
|C05|早期覆盖总览|[05-room](../complete/05-room.png)|历史旧稿|不纳入当前实现|
|C06|早期覆盖总览|[06-empty-auth](../complete/06-empty-auth.png)|历史旧稿|不纳入当前实现|
|C07|早期覆盖总览|[07-errors](../complete/07-errors.png)|历史旧稿|不纳入当前实现|
|C08|早期覆盖总览|[08-lifecycle](../complete/08-lifecycle.png)|历史旧稿|不纳入当前实现|
|C09|早期覆盖总览|[09-compatibility](../complete/09-compatibility.png)|历史旧稿|不纳入当前实现|
|F01|联机尺寸校对|[环境准备 · 尺寸校对](../fixed/01-environment.png)|补充参考|待还原与截图对照|
|F02|联机尺寸校对|[建立连接 · 尺寸校对](../fixed/02-connection.png)|补充参考|待还原与截图对照|
|F03|联机尺寸校对|[等待游戏确认 · 尺寸校对](../fixed/03-game-confirmation.png)|补充参考|待还原与截图对照|
|F04|联机尺寸校对|[访客房间 · 尺寸校对](../fixed/04-guest-room.png)|补充参考|待还原与截图对照|

## 实现顺序

1. 共用窗口、导航、首页全景、三面板与空态（H0 / 61 / 74）。
2. 实例与安装（M0 / 01 / 04 / 28—33 / 50—56）。
3. 联机大厅、房主/访客及完整流程（02—24）。
4. 资源与下载（M1 / 25—27 / 62）。
5. 账号、设置、外观与维护（34—49 / 57—73 / 75—80）。

## 统一处理

- 1120×760 为逻辑设计画布；不同尺寸原图等比映射，不拉伸整图。
- 原图保留不改；公共控件差异先遵循 ui-baseline.md，再记录必要设计调整。
- 轮播内容及后台上传最后接入；先实现空配置状态，不虚构推荐图片和公共数据。
- 软件必须用原生控件重建，不能用整张设计图冒充可操作界面。
- 每页记录参考图、实际截图、差异与交互检查；没有截图不得标注 1:1 验收通过。
