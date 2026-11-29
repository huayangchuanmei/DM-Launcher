# Account and data controls / 账号与数据控制

Updated: 2026-11-29

## Sign out / 退出账号

Use Settings → Account → Sign out. The reviewed implementation clears the launcher's account-manager records. This does not establish that all MSAL authentication cache entries or Microsoft browser cookies are deleted.

退出账号与撤销微软授权不是同一操作。当前退出实现不应宣传为“彻底删除所有登录凭据”。

## Clear launcher login cache / 清除启动器登录缓存

Use Settings → Account → Clear local login cache when no account operation is in progress. This removes the launcher's microsoft-account.bin and resets its account state. MSAL cache cleanup and end-to-end verification remain outstanding.

Do not delete unknown authentication files or other launchers' account stores. Browser sign-out and Microsoft account application-consent management are separate controls on Microsoft's website.

## Logs, settings and game data / 日志、设置与游戏数据

Exported reports remain in the location selected when exporting. Deleting an exported report does not remove its original game log. Game directories, saves, resource files, settings and room history are separate from the account cache.

Close the launcher and game before manual cleanup. Back up saves and configuration, identify the exact directory, and remove only data you intend to delete. Do not assume uninstalling the launcher deletes all user-selected game folders.

## Sharing reports / 分享报告

Review exported files before sharing. Remove account identifiers, server addresses and private file paths as appropriate. Do not upload access tokens, refresh tokens, account cache files, private resource keys or unrestricted room invitations to GitHub.

## Development limitations / 当前待完善事项

- Explicit MSAL cache removal on sign-out/cache cleanup and verification of account switching.
- A private contact route for sensitive privacy and security reports.
- Verification of each release's bundled files and network behavior.

These documents describe current controls; they do not implement the missing controls.
