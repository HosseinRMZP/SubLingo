# Security Policy

## Reporting a vulnerability

Please do not open a public issue for a security vulnerability. Use GitHub's private vulnerability reporting feature for this repository. Include the affected SubLingo version, reproduction steps, and the impact you observed.

SubLingo stores its database and logs under \`%LOCALAPPDATA%\SubLingo\`. OpenAI API keys are protected with Windows DPAPI for the current Windows user. Subtitle text is sent outside the computer only when an online translation provider is selected.
