# macOS 构建检查

仓库根目录的 `.github/workflows/ios-native-build.yml` 提供手动触发的原生宿主构建检查。工作流使用 Apple Silicon macOS runner，检查工具链，运行存档、整合包、联机和目录协议测试，再编译开发用应用。结果上传构建日志。

工作流尚未执行。启用前请检查仓库的 Actions 使用额度和计费设置。工作流不会发布应用或生成 IPA。

本地构建可在 Mac 的 `ios/` 目录执行 `bash build.sh`。需要真实设备签名和完整验收后才可交付安装包。
