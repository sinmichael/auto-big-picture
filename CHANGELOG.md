# Changelog

All notable changes to this project will be documented in this file.

## [Unreleased]

- Initial open-source release.
- Security: validate Steam executable paths, avoid shell execution for the fallback launch, bound native device-message reads, guard registry/config failures, and add top-level exception logging.
- Reliability: move scheduled work and logging off the UI thread, reduce duplicate window/monitor enumeration, and fix cancellation races.
- Build: retarget to .NET 10, pin CI actions, add format verification, tests, and SHA-256 checksums.
- Quality: centralize config validation, hotkey parsing, and device rule matching; extract logging, UI dispatch, config, startup registry, Steam launch, scheduling, and Big Picture window detection services; move device startup out of the constructor; remove unused window APIs; add unit tests.
- Fix: preserve config when monitor enumeration fails, retry failed launches without consuming cooldown, always request Big Picture close, and notify on hotkey registration failures after settings save.
- Docs: align example config, pull request checks, release checksum instructions, and CI trigger description.
