# 0007: License Grootscape under Apache-2.0

Status: Accepted.

## Context

Grootscape is a public repository. Before #20, it had no root license. The project uses C++23, .NET 10 and platform-specific hosts. It uses third-party dependencies and external research references. Their licenses do not become the project license.

## Decision

Use Apache License 2.0 for first-party software and documentation. Store the official, unmodified license text in [LICENSE](../../LICENSE). Use the SPDX identifier Apache-2.0 in license metadata.

Apache-2.0 permits use, modification, redistribution and commercial use, including proprietary derivatives. It provides an explicit patent grant and patent termination terms. MIT has fewer conditions but does not contain an explicit patent grant. GPL-3.0 imposes source-sharing conditions on distribution; AGPL-3.0 also imposes source-sharing conditions for applicable network use of modified software. Proprietary licensing would restrict reuse. The owner selected Apache-2.0 to permit broad reuse with explicit patent terms.

Retain third-party copyright, license and notice information. Do not relicense third-party components. Record the origin and license of game content and fixtures separately. The project license does not grant rights to external game assets, cache data or reference source. Do not distribute content without verified permission. A separate policy for future original game assets is not part of this decision.

## Consequences

Redistributors must comply with the license, including providing a copy of the license, retaining applicable notices and marking modified files as required. If a work includes a NOTICE file, preserve applicable attribution information as specified by the license. Apache-2.0 does not grant trademark rights except as stated in the license. The software has no warranty except where applicable law or a written agreement requires it.

Use a reviewed dependency license policy. Reject unknown or unapproved licenses before release. Generate deterministic THIRD_PARTY_NOTICES from the dependencies that the client build includes. Include required license texts and applicable upstream notices. Distinguish build and test tools from distributed components. Do not treat a license identifier alone as proof of compliance.

## Verification

[Issue #20](https://github.com/berniemackie97/grootscape/issues/20) tracks the license policy, C++ and NuGet dependency checks, notices in each client build, CI rejection tests and the normal verification suite. The root license must match the [official Apache license text](https://www.apache.org/licenses/LICENSE-2.0.txt). Use the [third-party policy and verification commands](../third-party/README.md) for implementation details. Issue #20 remains the verification record.

## Approval

Repository owner selected Apache-2.0 on 2026-11-28. The [owner decision in #20](https://github.com/berniemackie97/grootscape/issues/20) records that selection, and the owner added the root license in [PR #177](https://github.com/berniemackie97/grootscape/pull/177).
