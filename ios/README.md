# DM Launcher iOS

独立 iOS 移植工程。目标是与安卓 R42 的视觉、交互和核心功能保持一致。当前源码尚未完成移植，也没有经过 Xcode 编译或真机验收，暂无可交付 IPA。

## 工程

- `DMApp/` 包含 SwiftUI 界面、实例和资源管理、账号、下载及联机逻辑。
- `RuntimeHost/` 包含固定版本 Amethyst-iOS 原生宿主的准备和构建脚本。
- `tests/` 包含联机协议、存档及实例导入测试。
- [移植清单](PORTING-CHECKLIST.md)和[测试记录](TEST-RESULTS.md)列出未完成与未验证项目。
- [依赖许可](RuntimeHost/NOTICE.md)记录分发前需要核实的事项。

## Mac 开发构建

使用完整 Xcode、JDK 8、CMake、GNU Make、Git、Python 3、curl、rsync、Rust stable 和 protoc。原生宿主以 iOS ARM64 设备为目标，构建会下载 Java 8 Zero、17 和 21 运行时并验证固定 SHA-256。

    bash build.sh

脚本在新的临时目录准备并编译开发用 .app，输出目录路径。构建需要网络下载依赖。脚本不会生成 IPA 或配置开发者签名。详细说明见 [开发状态](DEVELOPMENT-STATUS.md)。

独立界面模拟器开发版可执行以下命令。此版本不包含原生游戏宿主。

    bash DMApp/run-simulator.sh

在 Mac 上执行存档和实例导入测试

    bash tests/check-world-archive.sh

Windows 可执行 `python test.py` 和 `python tests/test_room_wire.py`。这些测试无法证明 iOS 游戏运行成功。

## 验收与分发

完整游戏、模组、联机、输入和音频仍需在目标设备验证。侧载需要设备认可的签名与描述文件。完成许可核查和验收前不生成交付包。
