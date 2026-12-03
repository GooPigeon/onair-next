# Security policy

Do not include real access tokens, exported personal libraries, account files, original AIR/SWF files, or private media in reports. For a security issue, contact the repository owner through their GitHub profile before publishing sensitive details. There is no claim of independent security certification.

Only HTTPS Bangumi API traffic carries credentials, and only on authenticated routes. No telemetry, password login, executable download/update mechanism, embedded remote HTML, Flash or external command templates are implemented. User-provided playback links must be HTTPS and cannot include embedded credentials.

Token encryption protects the token at rest for the current Windows user; it does not protect against malware already running as that user. Local library backups contain personal collection information and comments. A shared Windows account can read its own library. Keep backups private.
