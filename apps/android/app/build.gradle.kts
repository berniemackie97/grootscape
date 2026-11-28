import java.security.MessageDigest
import java.util.zip.ZipFile
import org.gradle.api.DefaultTask
import org.gradle.api.file.ConfigurableFileCollection
import org.gradle.api.file.DirectoryProperty
import org.gradle.api.file.RegularFileProperty
import org.gradle.api.tasks.InputFile
import org.gradle.api.tasks.InputFiles
import org.gradle.api.tasks.OutputDirectory
import org.gradle.api.tasks.PathSensitive
import org.gradle.api.tasks.PathSensitivity
import org.gradle.api.tasks.TaskAction

plugins { alias(libs.plugins.android.application) }
val repositoryRoot = rootProject.layout.projectDirectory.dir("../..")
val engineVersion = providers.fileContents(repositoryRoot.file("VERSION")).asText.map { it.trim() }
android {
    namespace = "dev.grootscape"
    compileSdk = 36
    ndkVersion = "29.0.14206865"
    defaultConfig {
        applicationId = "dev.grootscape"
        minSdk = 28
        targetSdk = 36
        versionCode = 1
        versionName = engineVersion.get()
        ndk { abiFilters += listOf("arm64-v8a", "x86_64") }
        testInstrumentationRunner = "androidx.test.runner.AndroidJUnitRunner"
        externalNativeBuild {
            cmake {
                arguments += listOf("-DGROOTSCAPE_RENDERER=OFF", "-DBUILD_TESTING=OFF")
                targets += "grootscape_native"
            }
        }
    }
    externalNativeBuild {
        cmake {
            path = repositoryRoot.file("CMakeLists.txt").asFile
            version = "3.31.6"
        }
    }
    buildFeatures { buildConfig = true }
}
kotlin { jvmToolchain(17) }
dependencies {
    androidTestImplementation(libs.androidx.test.junit)
    androidTestImplementation(libs.androidx.test.runner)
    androidTestImplementation(libs.junit)
}

abstract class GenerateClientNotices : DefaultTask() {
    @get:InputFile
    @get:PathSensitive(PathSensitivity.NONE)
    abstract val projectLicense: RegularFileProperty

    @get:InputFile
    @get:PathSensitive(PathSensitivity.NONE)
    abstract val ndkNotice: RegularFileProperty

    @get:InputFiles
    @get:PathSensitive(PathSensitivity.NAME_ONLY)
    abstract val runtimeArtifacts: ConfigurableFileCollection

    @get:OutputDirectory
    abstract val outputDirectory: DirectoryProperty

    @TaskAction
    fun generate() {
        val notices = buildString {
            appendLine("Grootscape third-party notices")
            appendLine()
            appendLine("Android NDK toolchain notices (including bundled native runtime code)")
            appendLine(ndkNotice.get().asFile.readText())
            for (artifact in runtimeArtifacts.files.sortedBy { it.name }) {
                ZipFile(artifact).use { archive ->
                    val entries = archive.entries().asSequence().filter { entry ->
                        !entry.isDirectory && entry.name.matches(
                            Regex("(?i)(META-INF/)?(LICENSE|NOTICE|COPYRIGHT|DEPENDENCIES)([._-].*)?")
                        )
                    }.sortedBy { it.name }.toList()
                    if (entries.isEmpty()) {
                        val digest = MessageDigest.getInstance("SHA-256").digest(artifact.readBytes())
                            .joinToString("") { "%02x".format(it.toInt() and 0xff) }
                        check(artifact.name == "annotations-13.0.jar" &&
                            digest == "ace2a10dc8e2d5fd34925ecac03e4988b2c0f851650c94b8cef49ba1bd111478") {
                            "No embedded license or notice in ${artifact.name}; review the dependency before packaging"
                        }
                        appendLine()
                        appendLine("JetBrains Annotations 13.0 (org.jetbrains:annotations:13.0)")
                        appendLine("Copyright 2000-2013 JetBrains s.r.o.")
                        appendLine("Apache-2.0; see the accompanying LICENSE.")
                    }
                    for (entry in entries) {
                        appendLine()
                        appendLine("${artifact.name}: ${entry.name}")
                        appendLine(archive.getInputStream(entry).bufferedReader(Charsets.UTF_8).use { it.readText() })
                    }
                }
            }
        }
        val output = outputDirectory.get().asFile
        output.mkdirs()
        projectLicense.get().asFile.copyTo(output.resolve("LICENSE"), overwrite = true)
        output.resolve("THIRD_PARTY_NOTICES").writeText(notices, Charsets.UTF_8)
    }
}

androidComponents {
    val ndk = sdkComponents.ndkDirectory
    onVariants { variant ->
        val task = tasks.register<GenerateClientNotices>("generate${variant.name.replaceFirstChar { it.uppercaseChar() }}ClientNotices") {
            projectLicense.set(repositoryRoot.file("LICENSE"))
            ndkNotice.set(ndk.map { it.file("NOTICE.toolchain") })
            runtimeArtifacts.from(variant.runtimeConfiguration)
        }
        variant.sources.assets?.addGeneratedSourceDirectory(task, GenerateClientNotices::outputDirectory)
    }
}
