# DM iOS · Java 8 Zero 模拟器验证结果（Windows 静态排查阶段）

> **状态：未在 macOS / Apple Silicon iOS 模拟器实跑。**  
> 当前环境为 Windows，仅完成静态排查、错误处理加固、诊断日志完善及桌面端逻辑测试。未伪造 VM 属性、未跳过断言、未引入 JIT 权限，也不以桌面结果替代模拟器结果。

## 环境

- OS：Windows（无 Xcode / iOS Simulator / `xcrun` / Apple Silicon）
- Python：3.11.0
- JDK：OpenJDK 17.0.19（Zulu17.66+19-CA，`javac 17.0.19`）
- Bash：`bash -n smoke.sh` 可用（Git Bash），退出码 0

## 已执行的命令与结果

1. `python test.py`（基线 & 修改后复跑）：**通过**
   - `PASS: simulated VM names, real class loading`
   - `PASS: empty plugin rejected`
   - 仅出现预期内的 JDK 17 `-source 8` 未设置 bootstrap class path 警告。
2. `bash -n smoke.sh`：**通过**（`exit=0`，确认文件为 LF 换行，无 CRLF）。
3. `python smoke/smoke_test.py`（新增桌面端回归脚本，不替代模拟器运行）：**通过**
   - `PASS: smoke.sh Info.plist valid`
   - `PASS: smoke/main.m static safety checks`
   - `PASS: Java 8 bytecode major version == 52`
   - `PASS: valid external JAR service OK`
   - `PASS: empty JAR rejected (NoSuchElementException)`
   - `PASS: missing JAR rejected (FileNotFoundException)`
   - `PASS: empty JAR path rejected (IllegalArgumentException)`
   - `PASS: wrong provider output rejected (Provider check failed)`

## 修改清单（仅限 Antigravity 负责文件）

主线文件（`build.sh`、`prepare.py`、`verify.py`、`ZeroProbe.java`、`ProbeTest.java`、`test.py`）均未改动。

1. [smoke/main.m](file:///c:/Users/Administrator/Documents/ChatGPT/DM联机启动器/ios/smoke/main.m)
   - 修复 `dlerror()` 返回 `NULL` 时 `[NSString stringWithUTF8String:NULL]` 触发异常崩溃的风险；`dlsym` 前先调用 `dlerror()` 清除旧错误并输出具体原因。
   - 在 `dlopen`、`dlsym`、`JNI_CreateJavaVM`、`FindClass`、`CallStaticVoidMethod` 前增加 `[DM] stage=...` 日志，方便模拟器控制台精准定位首个失败阶段。
   - `JavaVMInitArgs.nOptions` 改为 `(jint)flags.count`，避免硬编码数量与数组不一致。
   - 增加 `env == NULL` 检查；Java 异常打印后调用 `ExceptionClear(env)`；区分缺失类 `dm/JarProbe` 与缺失方法 `run`。
2. [smoke/JarProbe.java](file:///c:/Users/Administrator/Documents/ChatGPT/DM联机启动器/ios/smoke/JarProbe.java)
   - 在构造 `URLClassLoader` 前校验 `file` 非空且为普通文件，否则分别抛出 `IllegalArgumentException` / `FileNotFoundException`。
3. [smoke.sh](file:///c:/Users/Administrator/Documents/ChatGPT/DM联机启动器/ios/smoke.sh)
   - 增加 `stage` 变量与 `ERR` trap，失败时打印 `[DM] FAILED stage=... rc=... work=...`。
   - 环境检查阶段输出 `uname -m`、`sw_vers`、`xcodebuild -version`、`xcrun simctl list devices booted`，并校验 `$jdk/include/jni.h` 与 `$jdk/include/darwin/jni_md.h` 存在。
   - 在 `unpack-zero` 阶段补齐与主线 `verify.py` 一致的解包完整性检查（`libjvm.dylib`、`libffi.8.dylib`、`rt.jar`、`jvm.cfg` 及 `release` 内 `JAVA_VERSION="1.8`）。
   - `vtool` 改写并签名后，输出 `libjvm.dylib` 与 `libffi.8.dylib` 的 `xcrun vtool -show-build` 和 `otool -L libjvm.dylib`。
   - 对 `.app` 执行 `codesign --verify --deep --strict "$app"`。
4. [smoke/smoke_test.py](file:///c:/Users/Administrator/Documents/ChatGPT/DM联机启动器/ios/smoke/smoke_test.py)（新增）
   - 覆盖 `smoke.sh` 内嵌 `Info.plist`、`smoke/main.m` 静态安全检查、Java 8 字节码主版本号 52、正常外部 JAR 以及空/缺失/空路径/错误返回值 4 类异常路径的桌面端回归测试。

## Apple Silicon Mac 实跑前关注点（未解决风险）

1. **`vtool` 平台标记 vs ABI / 系统接口兼容性**：原始 `libjvm.dylib` 为 iOS ARM64 真机二进制，`vtool -set-build-version 7 14.0 16.0` 仅改写平台标记，且 `sdk 16.0` 为硬编码；若在模拟器 `dlopen` 或 `JNI_CreateJavaVM` 阶段失败，需结合脚本输出的 `vtool -show-build` 与 `otool -L` 判断是依赖路径还是需要真正的模拟器版 JVM。
2. **`libffi.8.dylib` 解析路径**：`smoke.sh` 仅对 `DMProbe` 添加了 `-Wl,-rpath,@executable_path/zero/lib/server` 与 `@executable_path/zero/lib`；实跑时需确认 `otool -L libjvm.dylib` 是否通过 `@rpath` / `@loader_path` 正常解析到同目录 `libffi.8.dylib`。
3. **运行验收尚未完成**：需要在 Apple Silicon Mac 上只启动一台 iPhone 模拟器，执行：

```bash
python3 test.py && bash -n smoke.sh
set -o pipefail
bash smoke.sh 2>&1 | tee smoke.log
```

确认控制台先出现真实 `OpenJDK 64-Bit Zero VM` 与 `Java=1.8`，随后出现三条 `[DM]` 通过输出，保存截图和日志并重启应用复测一次。
