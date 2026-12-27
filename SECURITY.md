# Security

Report vulnerabilities privately through the repository's Security tab if available. Otherwise contact the maintainer privately before posting reproduction details. Never attach credentials or private media.

SwissCut is a desktop application. Open trusted projects and media with a current FFmpeg installation. The ordinary CLI and desktop have the user's normal file permissions. Use the stdio MCP entry point for delegated jobs, with a dedicated local workspace containing only authorized files. Its default read permission exposes project text, media names, paths and metadata to the client. Review your agent's own cloud settings. Enabling render also permits frame retrieval.

The server checks path containment, extensions, existing destinations, alternate streams and reparse points. It has no delete, shell or network tools. These checks are application controls. They cannot isolate a hostile local process racing filesystem changes, protect an agent with independent shell access or contain a vulnerable decoder. Use a low-privilege Windows account and exclude untrusted links and concurrent writers. Keep workspace sizes modest. See [limits](docs/Automation.md).

Keys use Windows Credential Manager per endpoint. Never put keys into URLs, prompts, projects or bug reports. AI proposals remain untrusted until the user reviews them. Use a local inference server with cloud routing disabled for offline work. A server on loopback can itself forward requests. Drafts, checkpoints, local settings, caches and activity logs persist under the current user's local application data. Activity records omit prompts, credentials and media content.
