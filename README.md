## 最新：开源异地联机

当前程序 `artifacts/DM启动器-开源异地联机/DMLauncher.exe`，分发包 `artifacts/DM启动器-开源异地联机.zip`。已接入免虚拟网卡的 EasyTier 创建房间、完整邀请加入、环境核对/准备、真实链路状态与停止清理。附改造组件源码和许可；不依赖自建服务器。验证边界及使用方法见 `artifacts/开源异地联机说明.md`。

## 最新：游戏合集与资源查询修复

当前程序 `artifacts/DM启动器-游戏合集与资源修复/DMLauncher.exe`，分发包 `artifacts/DM启动器-游戏合集与资源修复.zip`。支持自建合集、名称备注与12款图标、游戏改名收藏归类，并修复命名实例误用名称查询资源的问题。详见 `artifacts/游戏合集与资源修复说明.md`。

## 最新：扫描列表显示修复

`artifacts/DM启动器-扫描列表修复/DMLauncher.exe`，分发包 `artifacts/DM启动器-扫描列表修复.zip`。修复侧栏无法滚动导致新扫描实例不可见的问题，新增总数和完整目录提示。

## 最新：智能扫描导入

当前程序 `artifacts/DM启动器-智能扫描导入/DMLauncher.exe`，分发包 `artifacts/DM启动器-智能扫描导入.zip`。我的游戏新增电脑扫描及指定文件夹递归扫描，自动去重登记，支持进度和取消。详见 `artifacts/智能扫描导入说明.md`。

## 最新：恢复外观设计

当前程序 `artifacts/DM启动器-恢复外观设计/DMLauncher.exe`，分发包 `artifacts/DM启动器-恢复外观设计.zip`。主题页恢复 57 号设计的八款色卡和双栏首页预览，并接通真实保存与效果设置。

## 最新：实例筛选与导航优化

`artifacts/DM启动器-实例筛选与导航优化/DMLauncher.exe`，分发包 `artifacts/DM启动器-实例筛选与导航优化.zip`。已实现实例获取资源默认筛选、正式版本下拉、下载完成提示、设置和外观入口换位。

## 最新：资源下载流程改版

当前程序：`artifacts/DM启动器-资源下载流程改版/DMLauncher.exe`，分发包：`artifacts/DM启动器-资源下载流程改版.zip`。游戏版本完整目录、资源详情操作、分组版本列表及选择保存位置已接通。说明见 `artifacts/资源下载流程改版说明.md`。

## 最新可分发版本

`artifacts/DM启动器-共享资源分发版/DMLauncher.exe`，完整分发包 `artifacts/DM启动器-共享资源分发版.zip`。已内置经用户授权共用的 CurseForge 密钥，新用户无需个人配置；私有构建输入已排除 Git 跟踪。详见 `artifacts/共享资源分发说明.md`。

## 2026-11-24 CurseForge 最新补充

最新程序：`artifacts/DM启动器-CurseForge整合包安装/DMLauncher.exe`。已接通 CurseForge 热门资源查询、文件下载与 ZIP 整合包自动安装；详见 `artifacts/CurseForge整合包安装说明.md`。下方历史记录中的 CurseForge 未接通说明已由此更新。

# DM 联机启动器

## 2026-11-24 最新整合测试版

当前程序：`artifacts/DM启动器-功能整合测试版/DMLauncher.exe`。请保留完整文件夹。

模组、资源包、光影、数据包、MRPACK 安装与本地管理、世界备份恢复、持久启动设置、任务中心和下载复用已接通。详细测试与未完成项见 [交付记录](artifacts/交付说明-2026-11-24.md)。微软正版登录、公网部署、CurseForge 完整文件安装和自动更新仍未完成；不能把当前版本当作所有最终验收已通过的正式版。

以下内容为此前阶段记录，功能状态以最新交付记录为准。

# DM 联机启动器

独立 Windows 桌面启动器原型，借鉴 PCL 操作体验。

当前玩家端预览：`artifacts/player-room-fabric-preflight/DMLauncher.exe`。联机准备页可检查本机原版客户端、Windows 运行库、游戏资源及房间指定版本的 Fabric 依赖，并显示游戏版本所需的 Java 主版本。房主可复制局域网邀请、确认停止分享或重新预检发布。整合包确认页可查看已读取的清单并检查目标目录。轮播编辑和发布归独立运营工具，安排在软件主体完成后。

首页和共用窗口的截图对照见 [H0、61 与 M0 复验](docs/design/catalog/verification/shell-review-step2.html)。[联机入房截图复验](docs/design/catalog/verification/room-join-stages-step2.html)覆盖环境准备、网络检测和游戏确认。[逐项模组差异](docs/design/catalog/verification/layout-RoomModDifferences.png)显示哪些需要补齐或禁用。已有文件可校验后整理到[独立模组目录](docs/design/catalog/verification/layout-RoomLocalModPreparation.png)。

资源页新增[原版游戏](docs/design/catalog/verification/layout-OfficialGameVersions.png)，位于社区资源上方，可从 Mojang 官方清单选版本并下载客户端、官方资源和 Windows 运行库。

CurseForge 使用[独立查询服务](tools/CurseForgeRelay/README.md)，配置后「全部」可并行查询两个来源。

以下为早期原型与各页面开发记录。
顶部可切换清新原版、紧凑工作台、沉浸世界三种布局。
支持八款渐变主题、颜色输入、背景图片、背景显示方式、明暗调节与本地保存。
游戏启动、在线资源和跨地区联机仍在开发。

源码：src/DMLauncher。
第一版快照：snapshots/v1。
开发记录：docs/progress.md。

软件本体开发版：artifacts/software-preview/DMLauncher.exe。
已接入本机游戏目录导入、版本识别、实例选择与保存；首页显示真实实例。
启动、登录、下载、联机仍待接入，后台上传安排在软件主体之后。

当前设计还原版本：artifacts/design-replica-current/DMLauncher.exe（进行中，尚未通过1:1验收）。
统一设计图册：docs/design/catalog/index.html。当前软件与原图对照：docs/design/catalog/verification/comparison.html。

2026-11-05 最新实例管理还原预览：artifacts/instance-step1/DMLauncher.exe。
对照记录：docs/design/catalog/verification/instance-step1.html（图片内置，第一轮，尚未1:1验收）。

2026-11-05 最新本地模组页预览：artifacts/mods-step1/DMLauncher.exe；图片内置对照：docs/design/catalog/verification/mods-step1.html。
本轮支持只读本地模组文件列表、搜索与筛选；导入、启停、依赖解析尚未接入。

2026-11-05 最新世界页预览：artifacts/worlds-step1/DMLauncher.exe；内置图片对照：docs/design/catalog/verification/worlds-step1.html。
支持只读世界目录、缩略图和详情选择；备份、恢复与存档修改尚未接入。

2026-11-05 最新资源包页预览：artifacts/resourcepacks-step1/DMLauncher.exe；图片内置对照：docs/design/catalog/verification/resourcepacks-step1.html。
支持本地候选列表与顺序草稿交互；尚未读取或改写游戏启用配置，保存/导入禁用。

2026-11-05 最新光影页预览：artifacts/shaders-step1/DMLauncher.exe；图片内置对照：docs/design/catalog/verification/shaders-step1.html。
支持只读本地光影候选与搜索；当前配置读取、兼容检测、安装支持及实际切换尚未接入。

2026-11-05 最新世界数据包页预览：artifacts/datapacks-step1/DMLauncher.exe；图片内置对照：docs/design/catalog/verification/datapacks-step1.html。
支持所选世界的只读候选文件列表、返回保持选择和跨实例隔离；启停、备份与应用尚未接入。

2026-11-06 最新实例设置页预览：artifacts/instance-settings-step1/DMLauncher.exe；图片内置对照：docs/design/catalog/verification/instance-settings-step1.html。
支持本页继承/覆盖/恢复/取消预览；全局配置读取、持久化和启动应用尚未接入。

2026-11-06 最新全局游戏设置预览：artifacts/global-game-settings-step1/DMLauncher.exe；图片内置对照：docs/design/catalog/verification/global-game-settings-step1.html。
支持自动/手动内存、全屏、下拉选项与放弃更改预览；配置保存及启动应用尚未接入。

2026-11-06 最新Java自动管理预览：artifacts/java-management-step1/DMLauncher.exe；图片内置对照：docs/design/catalog/verification/java-management-step1.html。
实例选择与自动管理开关仅本页预览；Java检测、下载和手动指定尚未接入。

2026-11-06 最新Java手动指定预览：artifacts/java-manual-step1/DMLauncher.exe；图片内置对照：docs/design/catalog/verification/java-manual-step1.html。
模式切换、路径草稿、恢复和取消仅预览；Java校验及保存尚未接入。

2026-11-06 最新网络设置预览：artifacts/network-settings-step1/DMLauncher.exe；图片内置对照：docs/design/catalog/verification/network-settings-step1.html。
三模式及放弃更改仅本页预览；保存、探测与真实组网尚未接入。

2026-11-06 最新联机组件预览：artifacts/network-component-step1/DMLauncher.exe；图片内置对照：docs/design/catalog/verification/network-component-step1.html。
支持状态说明、安装信息缺项反馈及返回保留模式；组件检测、下载及安装尚未接入。

2026-11-06 最新连接诊断预览：artifacts/connection-diagnostics-step1/DMLauncher.exe；图片内置对照：docs/design/catalog/verification/connection-diagnostics-step1.html。
支持未知状态展示和报告结构预览；真实探测、日志读取、脱敏与导出尚未接入。

2026-11-06 最新存储总览预览：artifacts/storage-overview-step1/DMLauncher.exe；图片内置对照：docs/design/catalog/verification/storage-overview-step1.html。
显示实际数据目录和未知占用分类；统计、迁移与清理尚未接入。

2026-11-06 最新迁移确认预览：artifacts/storage-migration-step1/DMLauncher.exe；图片内置对照：docs/design/catalog/verification/storage-migration-step1.html。
支持来源、目标路径草稿和取消；实际预检、复制校验及目录切换尚未接入。

2026-11-06 最新迁移进度预览：artifacts/migration-progress-step1/DMLauncher.exe；图片内置对照：docs/design/catalog/verification/migration-progress-step1.html。
三阶段、零进度、任务详情及返回仅预览；真实迁移任务尚未接入。

2026-11-06 最新缓存清理预览：artifacts/cache-cleanup-step1/DMLauncher.exe；图片内置对照：docs/design/catalog/verification/cache-cleanup-step1.html。
分类选择、全选清空和返回仅预览；真实扫描、占用检测与删除尚未接入。

2026-11-06 最新诊断日志预览：artifacts/diagnostic-logs-step1/DMLauncher.exe；图片内置对照：docs/design/catalog/verification/diagnostic-logs-step1.html。
支持筛选草稿、未知空态及连接诊断入口；真实日志读取和脱敏导出尚未接入。

2026-11-06 最新异常退出排查预览：artifacts/crash-details-step1/DMLauncher.exe；图片内置对照：docs/design/catalog/verification/crash-details-step1.html。
支持实例上下文、未知排查线索及返回；真实崩溃记录解析、原因分析和报告导出尚未接入。

2026-11-06 最新维护更新预览：artifacts/maintenance-updates-step1/DMLauncher.exe；图片内置对照：docs/design/catalog/verification/maintenance-updates-step1.html。
支持版本状态说明、Java/组件导航和返回；真实更新、配置检查与修复尚未接入。

2026-11-06 最新四步安装向导预览：artifacts/install-wizard-step1/DMLauncher.exe；图片内置对照：docs/design/catalog/verification/install-wizard-step1.html。
版本/组件/配置/确认串通为草稿；示例不代表真实可安装清单，下载与安装尚未接入。

2026-11-06 最新Fabric版本详情预览：artifacts/fabric-selection-step1/DMLauncher.exe；图片内置对照：docs/design/catalog/verification/fabric-selection-step1.html。
显式示例版本选择、返回及切换清空已接入；真实版本清单/兼容/安装尚未接入。

2026-11-06 最新导入识别/目录冲突：artifacts/import-errors-step1/DMLauncher.exe；图片内置对照：docs/design/catalog/verification/import-errors-step1.html。
支持ZIP根清单只读检查、错误详情与目标空目录/冲突检查；包协议、依赖、复制安装尚未接入。

2026-11-06 最新主题与颜色预览：artifacts/appearance-themes-step1/DMLauncher.exe；图片内置对照：docs/design/catalog/verification/appearance-themes-step1.html。
八预设、自定义色值与局部效果预览；全局主题及保存尚未接入，已有背景功能保留。

2026-11-06 最新背景与可读性：artifacts/appearance-background-step1/DMLauncher.exe；图片内置对照：docs/design/catalog/verification/appearance-background-step1.html。
选图先预览再保存图片；类型、填充、模糊、遮罩及标语为页内预览，效果持久化尚未接入。

2026-11-06 最新首次配置引导：artifacts/first-run-setup-step1/DMLauncher.exe；图片内置对照：docs/design/catalog/verification/first-run-setup-step1.html。
存储位置卡片、只读目录/磁盘探测与关闭入口；目录应用、权限验证及后续步骤尚未接入，不自动弹出。

2026-11-06 最新离线首页：artifacts/offline-home-step1/DMLauncher.exe；图片内置对照：docs/design/catalog/verification/offline-home-step1.html。
手动离线浏览、本地管理和局域网未扫描入口；真实联网检测、发现、授权与启动尚未接入。

2026-11-06 最新资源搜索状态：artifacts/resource-search-step1/DMLauncher.exe；图片内置对照：docs/design/catalog/verification/resource-search-step1.html。
筛选、未知/来源缺失反馈及本地导航已接；空结果为布局测试状态，真实在线查询下载尚未接入。

2026-11-06 最新账号会话/多人权限：artifacts/account-states-step1/DMLauncher.exe；图片内置对照：docs/design/catalog/verification/account-states-step1.html。
日常未知与错误测试布局、统一入口和往返；微软登录/会话刷新/游戏资格及权限查询尚未接入。

2026-11-07 最新启动与内存设置：artifacts/launch-memory-step1/DMLauncher.exe；图片内置对照：docs/design/catalog/verification/launch-memory-step1.html。
两页草稿/窗口和内存联动；真实配置统一、检测、继承、持久化与启动应用尚未接入。

2026-11-07 本地皮肤首轮：artifacts/local-skin-step1/DMLauncher.exe；对照docs/design/catalog/verification/local-skin-step1.html。PNG纹理预览，3D/身份/保存/游戏应用未接入。

2026-11-07 高级参数预览：artifacts/advanced-launch-step1/DMLauncher.exe；对照docs/design/catalog/verification/advanced-launch-step1.html。参数仅草稿，未执行或保存。
