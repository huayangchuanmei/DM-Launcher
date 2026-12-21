# Code signing policy

The Windows source build is unsigned. No signing provider has approved this project. The proposed committer, reviewer of outside contributions and release approver is [huayangchuanmei](https://github.com/huayangchuanmei). Each signing request requires manual approval. Only DM-built executables and assemblies are candidates for signing. Upstream files retain their original signatures. See [Privacy](PRIVACY.md).

## Windows 源码构建

在全新 Windows x64 工作目录安装 .NET 9 SDK、JDK 17、Python 3.11 和 NSIS 3。将 makensis.exe 加入 PATH 或设置 DM_MAKENSIS 指向它。运行以下命令。

    python -X utf8 tools/package-win2.py

脚本从 Maven Central 下载 ASM 9.9 并核对 SHA-256，编译联机适配器和 Windows 程序，再生成 ZIP 和安装程序。公开构建排除本机 CurseForge 凭据。GitHub Actions 的 Windows source build 在 codex/windows-signing 分支推送时运行，也可在合并到默认分支后手动运行。请勿将验证产物作为完整发行版分发，构建未附带 EasyTier 和 Terracotta 可执行文件、光影包和完整皮肤库，相关功能受限。

## V1.0.1 U3

新配置使用奶油云岛和青色角色。公开构建的衣柜仅列出随包提供的青色皮肤。官网的完整发行包与公开验证构建包含的第三方资源不同。

商店验证包需先按上述步骤还原依赖并生成联机适配器，再安装 Pillow 并运行 python tools/package-store.py。LocalCheck 使用临时身份，仅供验证。商店版由 Microsoft Store 管理更新。Windows 官网版保留独立更新流程。
