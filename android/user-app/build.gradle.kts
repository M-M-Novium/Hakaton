plugins {
    id("com.android.application")
    id("org.jetbrains.kotlin.android")
    id("org.jetbrains.kotlin.plugin.compose")
    id("com.google.devtools.ksp")
}

val catalogAssets by tasks.registering(Copy::class) {
    from(rootProject.file("../catalog")) {
        include("*.json")
        into("catalog")
    }
    into(layout.buildDirectory.dir("generated/catalog-assets"))
}

android {
    namespace = "com.tapni.user"
    compileSdk = 34

    buildFeatures {
        compose = true
    }

    sourceSets.getByName("main").assets.srcDir(catalogAssets)

    defaultConfig {
        applicationId = "com.tapni.user"
        minSdk = 24
        targetSdk = 34
        testInstrumentationRunner = "androidx.test.runner.AndroidJUnitRunner"
        versionCode = 1
        versionName = "1.0"
    }

    compileOptions {
        sourceCompatibility = JavaVersion.VERSION_17
        targetCompatibility = JavaVersion.VERSION_17
    }
    kotlinOptions {
        jvmTarget = "17"
    }
}

dependencies {
    implementation(project(":nfc-core"))
    implementation("androidx.activity:activity-compose:1.9.3")
    implementation("androidx.biometric:biometric:1.1.0")
    implementation("androidx.core:core-splashscreen:1.0.1")
    implementation("com.journeyapps:zxing-android-embedded:4.3.0")
    implementation(platform("androidx.compose:compose-bom:2024.10.00"))
    implementation("androidx.compose.material3:material3")
    implementation("androidx.compose.ui:ui")
    implementation("androidx.room:room-runtime:2.6.1")
    implementation("net.zetetic:sqlcipher-android:4.6.1@aar")
    ksp("androidx.room:room-compiler:2.6.1")
    testImplementation("junit:junit:4.13.2")
    testImplementation("com.google.code.gson:gson:2.11.0")
    testImplementation("org.json:json:20240303")
    androidTestImplementation("androidx.test.ext:junit:1.2.1")
    androidTestImplementation(platform("androidx.compose:compose-bom:2024.10.00"))
    androidTestImplementation("androidx.compose.ui:ui-test-junit4")
    debugImplementation("androidx.compose.ui:ui-test-manifest")
    androidTestImplementation("androidx.test:runner:1.6.2")
}

tasks.withType<Test>().configureEach {
    dependsOn(catalogAssets)
    systemProperty("tapni.catalog.source", rootProject.file("../catalog/profile-keys.json").absolutePath)
    systemProperty("tapni.catalog.packaged", catalogAssets.get().destinationDir.resolve("catalog/profile-keys.json").absolutePath)
}

tasks.matching { it.name.startsWith("merge") && it.name.endsWith("Assets") }.configureEach {
    dependsOn(catalogAssets)
}

ksp {
    arg("room.schemaLocation", "$projectDir/schemas")
}
