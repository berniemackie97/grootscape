# Third-party dependency policy

Grootscape uses Apache-2.0 for first-party software and documentation. Third-party licenses remain in force. Review the license, version, source identity, redistribution terms and required notices before adding or updating a dependency. Do not use an SPDX label alone as proof of compliance.

## NuGet

Use the repository-local `nuget-license` 4.0.19 tool (source [4c9541d](https://github.com/sensslen/nuget-license/tree/4c9541dce4c5714e49d11b9fda7c8217d4de3e11)). Restore the solution in locked mode before scanning. Scan direct and transitive packages, including test projects. The tool must reject unknown licenses and licenses outside [the allowlist](allowed-nuget-licenses.json). A new license requires review; do not bypass the check with package-name exclusions. CI exercises rejection with a deliberately incompatible allowlist on the existing restored server dependency graph, without adding an unnecessary package to the repository.

## C++

CMake fetches SDL3 by a pinned archive SHA-256 and verifies its license against the reviewed upstream text. The approval in `cmake/ApprovedSDL.cmake` binds the reviewed archive to its notice bundle; updating the source pin requires reviewing and updating this approval. CI exercises the same gate with an unapproved archive digest. This is an archive-specific check, not a general C++ source license classifier. New C++ dependencies need their own review and integration with the build and notices. Source overrides are not supported by this build contract.

SDL3 source: [f00dc919](https://github.com/libsdl-org/SDL/tree/f00dc919ca35b9756316e86c4777392de442f9b2). The notice bundle includes SDL, selected BSD terms for HIDAPI, yuv2rgb, stb_image MIT terms and libm copyright notices. SDL test sources are not shipped. Preserve upstream source notices when distributing source.

## Client artifacts

- Desktop: CMake generates and copies the notice file and root license next to the executable; the install target includes both.
- Browser: CMake includes SDL notices and runtime license texts from [Emscripten 4.0.20](https://github.com/emscripten-core/emscripten/tree/4.0.20), including musl and LLVM runtime components. The files accompany the JavaScript and WebAssembly output.
- Swift: the version host links the first-party native archive, not SDL; CMake generates the resource directory before SwiftPM builds the host. Ship the resource bundle with the executable.
- Android: Gradle generates assets per variant from the installed NDK toolchain notice and embedded license/notice files in resolved runtime archives. Missing embedded notices fail packaging unless the exact artifact has a reviewed fallback. JetBrains Annotations 13.0 has no embedded notice. Its [published POM](https://android.googlesource.com/platform/prebuilts/tools/+/b7fcb9f48f5bc62f89295f00f8e5e2ed4c675c15/common/m2/repository/org/jetbrains/annotations/13.0/annotations-13.0.pom) declares Apache-2.0, and the [Android R8 SBOM](https://android.googlesource.com/platform/prebuilts/r8/+/cc6c1c8d0590e54e0b8a4873cb1814db87a486b2/r8.spdx.json) records its SHA-256. The fallback is limited to the exact SHA-256; the accompanying root LICENSE supplies the license text. Kotlin stdlib 2.2.10 also lacks embedded notice files. Its [versioned license inventory](https://github.com/JetBrains/kotlin/blob/v2.2.10/license/README.md) records Apache-2.0 and the applicable standard-library third-party terms (GWT, ThreeTenBP, Guava and Boost). The [published mirror checksum](https://cloudsmith.io/~scandit/repos/maven/packages/detail/maven/kotlin-stdlib/2.2.10/a%3Dnoarch%3Bxg%3Dorg.jetbrains.kotlin/) identifies the JAR. The build checks the exact digest and includes the reviewed texts. Keep fallback files under `docs/third-party/android/`, named by the SHA-256 of the reviewed artifact. A dependency version or content change requires a new review. Instrumentation test dependencies are not part of the app runtime notice file.

These notices cover the configured product dependencies and selected toolchain runtime texts. Build tools and operating system libraries are not redistributed as separate components by the current client packaging. Review linked and packaged runtime components and their notices when toolchains, platform dependencies, or packaging change. The package-specific checks are not a substitute for a release license audit.

## Content

Research references and external game assets are not covered by the project license. Verify rights and record provenance before import or distribution. The original region fixture remains test-only until its license metadata is approved.
