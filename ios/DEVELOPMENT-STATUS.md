# DM iOS 开发状态

目标为安卓 R42 的视觉、交互和核心功能。独立工程位于 DMApp/，原生宿主集成脚本位于 RuntimeHost/。当前尚未达到完整移植标准，未生成 IPA。

## 构建入口

界面开发版可在 Mac 上执行 `bash DMApp/run-simulator.sh`。原生构建通过 Xcode SDK 交叉编译 iOS ARM64 设备版，不要求 Mac 本机是 ARM64；Intel Mac 是否能完成这套较新 Xcode 工具链构建仍须实际运行确认。原生运行宿主准备并构建

    bash RuntimeHost/prepare-host.sh /tmp/dm-native-host
    DM_ENABLE_EASYTIER=1 bash RuntimeHost/build-host.sh /tmp/dm-native-host
    bash RuntimeHost/audit-app.sh /tmp/dm-native-host/Natives/build/AngelAuraAmethyst.app

需要完整 Xcode、JDK 8、CMake、GNU Make、Git、Python 3、curl 和 rsync。EasyTier 需要 Rust stable、Cargo 和 protoc。脚本优先使用本地 EasyTier 源码，缺少时从仓库内的源码 ZIP 解压。构建脚本下载固定版本的 Amethyst-iOS 和 Java 8/17/21 ARM64 运行时，产物为未签名开发用设备版 .app。当前脚本尚未经过 Xcode 编译验证。

原生宿主以 iOS 设备为构建目标。DMApp/run-simulator.sh 只运行不含游戏 JVM 的界面版，不能验证原生宿主或游戏。真实侧载需要有效的个人开发签名和匹配描述文件。当前未配置签名或生成 IPA。

## 运行层参考

RuntimeHost 基于 [Amethyst-iOS](https://github.com/AngelAuraMC/Amethyst-iOS) 固定提交 f98c4133c72d39e06ceac42b57cc4477c52105fc，接入 Java 8 Zero、17、21 ARM64 运行时与图形、输入桥接。准备脚本移除上游 JIT 启动及库验证绕过路径，并按 Minecraft 元数据选择 Java 主版本。运行时文件已固定哈希和保留 legal 目录，仍需 Mac 编译与启动验证。部分依赖许可仍需核查，尤其是 LWJGLX。分发前需保留许可和对应源码。

## 测试范围

Windows 已验证宿主补丁能应用到固定上游提交，并通过 Java 探针桌面测试。缺少 Xcode，尚未完成 Swift 编译、iOS 模拟器、真机签名、游戏启动和跨端联机验证。原生账号和 DM 账号界面尚未统一，视觉和功能仍有差距。详细状态见 PORTING-CHECKLIST.md。
