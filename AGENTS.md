# Grootscape contribution rules

- Deliver a complete, verifiable slice through its normal entry point. Leave placeholders and TODOs out of the implementation. Track future work in issues with acceptance criteria. Merge code only when its promised behavior works and all required checks pass.
- Confirm decisions about product scope, compatibility targets, and platform dependencies before implementing them. Keep working on agreed scope while those decisions are open.
- Record significant architecture decisions in [the ADR index](docs/decisions/README.md). Review the decision and its consequences before implementing it. Keep accepted decisions and their replacements traceable.
- Prefer direct implementations. Add abstractions when a real boundary or multiple callers justify them. Give each file a cohesive responsibility and put shared logic in one place.
- Keep the server one deployable host (`Grootscape.Server`) organized in feature folders. Put game rules in `Grootscape.World` and the wire codec in `Grootscape.Protocol`; neither references ASP.NET. Keep shared client code in the C++23 engine and platform-specific lifecycle and system integration in the app hosts.
- Treat `protocol/` as the wire contract. Change the specification, the fixtures, and both codecs together.
- Keep game rules independent of transport, graphics, and persistence. Establish those boundaries when the first behavior crosses them. Give mutable world state one owner and document ordering at each boundary.
- Follow [the project licensing decision](docs/decisions/0007-project-licensing.md). Retain applicable third-party license texts and notices. Do not distribute assets without verified permission.
- Pin behavior and compatibility to a named upstream revision and reproducible evidence when a slice depends on TSPS. Preserve component license notices and record provenance before importing third-party code or data. Use original or appropriately licensed assets in the repository and verification fixtures.
- For behavior or content changes, follow [the research workflow](docs/research.md): inspect revision-appropriate evidence before implementation, cross-check claims, and record sources and unresolved discrepancies. Prefer local research indexes when available; missing results do not establish missing game behavior.
- Cover changes to externally visible behavior with a focused regression check. Measure performance claims against a repeatable workload and keep the measurement alongside its results.
- Run the verification commands in the README before handing off a change. Report the checks run and any external validation still required.

- Submit all changes to `main` through pull requests. Require all 12 Verify jobs and the Commit metadata check to pass, keep the branch up to date, and resolve all review conversations before merging.
- Use squash or rebase merges to preserve linear history. Do not force-push, delete, or bypass protection on `main`. Independent approving reviews are encouraged but not mandatory. The repository owner controls merges and must satisfy the same rules.
