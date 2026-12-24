# DM Android → iOS 移植清单

基准为 android/README.md 和 android/app/src/main/java/com/dm/launcher/。iOS 源码位于 DMApp/ 和 RuntimeHost/。本清单记录源码状态，尚无 Xcode 编译或 iOS 运行验收记录。安卓自身未完成的功能单独标明。

| 功能 | 安卓依据 | iOS 当前状态 | 待完成 |
|---|---|---|---|
| 首页、分类导航 | MainActivity、HomeScreen | 部分实现 | 已按 R42 源码调整首页卡片，实际屏幕对比、历史返回、下载入口待做 |
| 背景与主题 | ThemeEditor、Ui | 部分实现 | 已复用安卓背景、预设配色和预览选择，细项颜色编辑与渲染对比待做 |
| 实例列表 | LauncherStore | 部分实现 | 扫描导入、实例目录隔离、合集 |
| 改名、收藏、选择 | LauncherStore | 已写源码 | 模拟器交互和持久化验证 |
| 设置备份 | SettingsBackup | 部分实现 | 已写 iOS 设置和实例记录导入导出，资源文件未包含，待验证恢复 |
| 官方版本目录 | MobileCatalog | 已写源码 | 网络和错误恢复验证 |
| 客户端下载 | MinecraftLaunchPlan | 部分实现 | 已写客户端、Java 依赖、资源索引与对象的下载校验和缓存，规则适配及完整启动待验证 |
| 下载任务 | DownloadService、SetupQueue | 部分实现 | 游戏文件准备已有阶段进度和取消，独立任务队列、后台与文件另存待做 |
| 模组与资源管理 | LocalResourceManager | 部分实现 | 已写本地文件导入删除及模组启停，导出和实例迁移待做 |
| Modrinth | ResourceApi、ResourceScreen | 部分实现 | 已写模组、资源包、光影搜索，加载器筛选、必需依赖下载及 SHA-512 校验，网络与兼容性待验证 |
| 游戏目录导入 | ArchiveImporter | 部分实现 | 已写 ZIP 流式解压、版本识别、共享文件冲突检查和回滚，Mac 测试及实际启动待验证 |
| 整合包 | PackSegments、CurseForgePackConverter | 部分实现 | 已写 Modrinth 原版、Fabric、Quilt 导入、SHA-512 校验及覆盖文件处理。Forge、CurseForge 整合包和实际启动待做 |
| Java 运行时 | AndroidRuntime、GameRuntimeService | 部分实现 | 构建脚本接入 Java 8 Zero 与 Amethyst 固定提交声明的 Java 17/21 ARM64 运行时，已核验三个输入包哈希、JVM/JLI Mach-O 和 legal 目录；iOS 编译、运行时装载、模组兼容和真机验证待做 |
| 原版游戏启动 | MinecraftLaunchPlan、GameActivity | 部分实现 | 已写原生宿主调用，游戏启动、渲染和生命周期待验证 |
| Fabric、Quilt | FabricLaunchPlan、QuiltLaunchPlan | 部分实现 | 已写加载器元数据安装与实例创建，启动及实际模组测试待做 |
| Forge、NeoForge | ForgeInstallPlan、QuiltLaunchPlan | 部分实现 | 已写 Forge/NeoForge Maven 版本查询、游戏版本筛选、校验和下载及原生运行入口；Java 17/21 运行时现已接入构建暂存，但安装流程与实际运行仍待 Mac 验证 |
| 图形与音频 | GameViewport、ShaderRenderer | 复用宿主源码，未验证 | Amethyst 宿主包含游戏渲染和音频路径，DM 实例启动接入、模组兼容与设备效果待验证 |
| 触控与键盘 | GameTouchControls、TouchLayout | 复用宿主基础输入，部分实现 | 宿主含触控、键盘和手柄桥接；安卓自定义按键布局映射、多点操作和外设验收待做 |
| 微软登录 | MicrosoftGameAccount | 部分实现 | 已写设备码、刷新、Keychain 和游戏权限检查；真实授权和游戏会话接入待验证 |
| 离线玩家 | LauncherStore | 部分实现 | 名称校验及游戏参数接入 |
| 房间邀请 | RoomInvitation、RoomInviteLink、RoomDirectory | 部分实现 | 已写邀请解析、房主分享、HTTPS 房间号申请与查询、续期和游戏内联机入口。局域网广播和 iOS 运行验证待做 |
| EasyTier | EasyTierTransport、RoomService | 部分实现 | 已写 FFI、配置和来宾启动入口，Rust iOS 编译、路由、房主与真实互联待验证 |
| 模组同步 | RoomModSync、RoomSession | 部分实现 | 已写来宾清单摘要、传输和新实例导入，跨端验证待做 |
| 房间历史与恢复 | RoomHistory、RoomRecovery | 部分实现 | 已写不保存密钥的历史、来宾状态监测与分级重试，跨端恢复待验证 |
| 世界管理 | WorldArchiveImporter、WorldDataPacks | 部分实现 | 已写 ZIP 导入导出、数据包启停与导入、备份恢复，Swift 运行与设备测试待做 |
| 性能与诊断 | PerformancePanel、CrashAdvice | 缺失 | FPS、崩溃日志、诊断 |
| 外观与角色 | Wardrobe、AvatarActivities、RoomSkins | 部分实现 | 已写本地皮肤和披风导入、可旋转预览、CustomSkinLoader 配置及房间皮肤交换。内置衣柜、正版上传与跨端皮肤实测待做 |
| 截图与更新 | ScreenshotGallery、LauncherUpdates | 部分实现 | 已写实例截屏浏览、分享和删除，设备验证与更新流程待做 |
| 模拟器构建 | Android Gradle 工程 | 仅有脚本 | Intel / ARM Xcode 编译与安装验证 |

## 验收顺序

1. 在目标 Mac 编译并安装界面，验证导航、设置和实例持久化。
2. 验证官方下载、摘要、失败恢复及资源导入。
3. 在可用的 iOS 运行环境启动 1.16.5，进入世界、移动、存档并重载。
4. 分别验证 Fabric、Forge 和真实整合包，记录版本与错误。
5. 验证 Windows / Android / iOS 房间互联及模组同步。
6. 在真实 iPhone 上验证签名、免 JIT、内存和稳定性。

目前缺少 macOS/Xcode 和 iPhone 实测环境。模拟器界面通过也不能证明真机游戏可用。完成全部目标前不发布移植包。
