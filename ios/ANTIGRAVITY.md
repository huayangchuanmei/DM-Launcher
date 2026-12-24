# Antigravity 交接｜DM iOS · Java 8 Zero 模拟器验证

请直接接手独立模拟器测试，完成构建、运行、必要修复和证据回传。先读本文件及 README.md。以下命令在本文件所在目录执行。项目内对应 ios/。源文件目前未提交，交接包是本次基线，请保留原件。本文件描述的独立 smoke 测试仍使用 MaLauncher Zero 包。完整宿主构建已切换到来源可追溯的 PojavLauncher Zero 包，详见 RuntimeHost/NOTICE.md。

## 分工

- Antigravity 负责 smoke.sh、smoke/main.m、smoke/JarProbe.java、smoke/Example.java。可新增 smoke/ 下的测试和 RESULTS.md。目标是在 Apple Silicon Mac 的 iPhone 模拟器中真实启动 Java 8 Zero，加载独立 JAR 并执行服务。用户没有 iPhone。
- 主线保留 build.sh、prepare.py、verify.py、ZeroProbe.java、ProbeTest.java、test.py，以及 MaLauncher 的 JLI 启动、图形渲染、游戏与模组验证、DM 联机。共享文件如需修改，请在 RESULTS.md 给出建议或单独补丁。不要改动安卓、Windows 工程或其他工作区改动。
- 优先保留原版 Java 和模组生态。目标版本 1.16.5。此轮不接入 Horizon，不改游戏内容，不需要登录、下载游戏、上传源码或发布 IPA。

## 现状和依据

本轮交接前在 Windows 复跑 python ios/test.py，通过真实的动态加载、外部 JAR 服务调用与空 JAR 拒绝测试。ProbeTest.java 主动替换了 JVM 名称及版本属性，桌面结果不能证明免 JIT。python ios/verify.py upstream/ma-fixture 已通过，只检查本地手工组装目录，交接包不含该目录。尚无 Mac 编译、模拟器运行、真机、游戏、Forge 或 Fabric 成功记录。

独立测试使用 UIKit + JNI_CreateJavaVM。完整启动器使用 JLI_Launch，两者入口不同。完整工程基于 https://github.com/TomaTheLoser/MaLauncher/tree/ba354f9cf27f221e2dc962857ee9ca3e9a252b13 ，通过 prepare.py 给临时检出目录打补丁。独立测试不需要这个仓库。

## 执行顺序

1. 记录 uname -m、sw_vers、xcodebuild -version、/usr/libexec/java_home -V 和 xcrun simctl list devices booted。需要 Apple Silicon 原生终端、完整 Xcode、iOS 模拟器运行时、带 JNI 头文件的 JDK 8 和 Python 3.8+。只启动一台 iPhone 模拟器。
2. 执行 python3 test.py 和 bash -n smoke.sh。再在 Bash 中执行以下命令，保留首个失败位置。脚本会连接控制台，输出结果后可按 Ctrl+C 断开。

    set -o pipefail
    bash smoke.sh 2>&1 | tee smoke.log

3. 脚本自动下载约 43 MiB 的 Zero 包。如已有原始包可设置 DM_ZERO_ARCHIVE 为其绝对路径。若校验失败，核对来源，保持校验开启。SHA-256 为 36d2d311e93dd26ef9fa73e7ebe9f8c5cf9fb4ee25e0365e2f16e6e05c3fb288，来自本地下载样本。
4. 按下载、解包、平台转换、签名、编译、安装、dlopen、JNI 初始化、Java 调用分阶段定位。原始 lib/server/libjvm.dylib 是 ARM64 真机二进制，依赖同目录 libffi.8.dylib。vtool 只改变平台标记，无法保证 ABI 或系统接口兼容。检查脚本打印的临时目录，使用 xcrun vtool -show-build、otool -L 和 codesign --verify 检查实际产物。若需真正的模拟器版 JVM，记录错误和所需构建目标，不把它推断为真机失败。
5. 若当前只有 Windows 或 Intel Mac，继续做静态排查、测试错误处理和完善诊断，明确注明未实跑。不要伪造 VM 属性、跳过断言、引入 JIT 权限或以桌面结果替代模拟器结果。

## 验收与回传

模拟器控制台应先出现真实 VM 名称 OpenJDK 64-Bit Zero VM、Java 1.8，再出现以下输出。保存模拟器截图和日志，重启应用复测一次。

    [DM] Java 8 Zero + dynamic class loading OK
    [DM] External JAR service OK
    [DM] PASS   Java 8 Zero + external JAR

在 RESULTS.md 写明环境、命令、修改清单、两次运行结果和首个未解决错误。返回改动文件、RESULTS.md 和脱敏后的相关日志片段。若失败，请附最小复现及下一步。独立探针成功仅证明模拟器里的 JNI 和示例 JAR 路径，不能证明真机权限、游戏可玩性或实际模组兼容性。
