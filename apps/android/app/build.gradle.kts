import java.security.MessageDigest
import java.util.zip.ZipFile
import org.gradle.api.DefaultTask
import org.gradle.api.file.ConfigurableFileCollection
import org.gradle.api.file.DirectoryProperty
import org.gradle.api.file.RegularFileProperty
import org.gradle.api.tasks.InputDirectory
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

    @get:InputDirectory
    @get:PathSensitive(PathSensitivity.RELATIVE)
    abstract val reviewedNotices: DirectoryProperty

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
                        val reviewed = reviewedNotices.file("$digest.txt").get().asFile
                        check(reviewed.isFile && reviewed.length() > 0) {
                            "No embedded or reviewed license notice in ${artifact.name} (SHA-256 $digest)"
                        }
                        appendLine()
                        appendLine("${artifact.name}: reviewed notice (SHA-256 $digest)")
                        appendLine(reviewed.readText())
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
            reviewedNotices.set(repositoryRoot.dir("docs/third-party/android"))
            runtimeArtifacts.from(variant.runtimeConfiguration)
        }
        variant.sources.assets?.addGeneratedSourceDirectory(task, GenerateClientNotices::outputDirectory)
    }
}
