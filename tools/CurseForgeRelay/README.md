# CurseForge 搜索服务

搜索服务与玩家端分开运行。服务只提供 Minecraft 社区资源查询。

1. 在服务主机的私有环境变量中配置 `DM_CURSEFORGE_API_KEY`，再启动服务。
2. 本地验证时运行 `dotnet run --project tools/CurseForgeRelay --urls http://127.0.0.1:5154`。
3. 给启动器进程设置 `DM_CURSEFORGE_RELAY_URL` 为服务地址。公网服务使用 HTTPS。本地测试也接受回环 HTTP。
4. 在「资源」选择 CurseForge 或「全部」后发起搜索。

玩家端只需要服务地址。搜索响应包含项目名称、作者、简介和官方项目链接。未设置密钥时服务返回 503。
