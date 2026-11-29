# Security reporting / 安全问题反馈

DM Launcher is under development and does not currently offer a stable supported-release policy or guaranteed response time.

## Sensitive reports / 敏感报告

Do not put credentials, exploit payloads containing private data, account cache files, resource API keys, private addresses or full unredacted logs into public Issues.

If this repository offers GitHub's private vulnerability reporting, use Security → Report a vulnerability. Availability of that feature has not been verified by this document. If it is unavailable, open a public Issue containing only a request for a private reporting channel, with no vulnerability details or personal information. A dedicated private reporting channel remains to be established.

## Safe report contents / 可提供的信息

Include the affected version or commit, operating system, a minimal reproduction using test data, expected/actual results and a description of impact. Share sensitive details only after a private route is established.

## Credential exposure / 凭据泄漏

Removing a value from the latest file does not erase repository history or revoke the credential. Revoke/rotate affected credentials through the issuing provider and check published packages and history. Public application Client IDs are identifiers, not authentication secrets.

No security audit, vulnerability-free guarantee or Mojang/Microsoft endorsement is implied.
