plugins { id("com.android.application"); id("org.jetbrains.kotlin.android") }

android {
    namespace = "com.example.nfcbridge"
    compileSdk = 34
    defaultConfig { applicationId = "com.example.nfcbridge"; minSdk = 24; targetSdk = 34; versionCode = 1; versionName = "1.0" }
    buildTypes { getByName("debug") { isDebuggable = true; manifestPlaceholders["usesCleartextTraffic"] = "true" }; getByName("release") { isMinifyEnabled = false; manifestPlaceholders["usesCleartextTraffic"] = "false" } }
    compileOptions { sourceCompatibility = JavaVersion.VERSION_17; targetCompatibility = JavaVersion.VERSION_17 }
    kotlinOptions { jvmTarget = "17" }
    testOptions { unitTests.isReturnDefaultValues = true }
}

dependencies {
    implementation("com.squareup.okhttp3:okhttp:4.12.0")
    testImplementation("junit:junit:4.13.2")
}
