package com.tapni.user

import androidx.compose.foundation.isSystemInDarkTheme
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Shapes
import androidx.compose.material3.Typography
import androidx.compose.material3.darkColorScheme
import androidx.compose.material3.lightColorScheme
import androidx.compose.runtime.Composable
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.text.TextStyle
import androidx.compose.ui.text.font.Font
import androidx.compose.ui.text.font.FontFamily
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.em
import androidx.compose.ui.unit.sp
import com.tapni.user.R

// The WebApp's design tokens (webapp/src/index.css), light and dark, so both apps read as one product.
private val Light = lightColorScheme(
    primary = Color(0xFF245544),
    onPrimary = Color(0xFFFFFFFF),
    primaryContainer = Color(0xFFEEF4EF),
    onPrimaryContainer = Color(0xFF245544),
    secondary = Color(0xFF245544),
    onSecondary = Color(0xFFFFFFFF),
    secondaryContainer = Color(0xFFEEF4EF),
    onSecondaryContainer = Color(0xFF245544),
    tertiary = Color(0xFF885615),
    onTertiary = Color(0xFFFFFFFF),
    tertiaryContainer = Color(0xFFF8F3E9),
    onTertiaryContainer = Color(0xFF885615),
    background = Color(0xFFF8FAF9),
    onBackground = Color(0xFF202D29),
    surface = Color(0xFFF8FAF9),
    onSurface = Color(0xFF202D29),
    surfaceVariant = Color(0xFFEDF1EF),
    onSurfaceVariant = Color(0xFF56635D),
    surfaceContainerLowest = Color(0xFFFFFFFF),
    surfaceContainerLow = Color(0xFFFFFFFF),
    surfaceContainer = Color(0xFFFFFFFF),
    surfaceContainerHigh = Color(0xFFFFFFFF),
    surfaceContainerHighest = Color(0xFFFFFFFF),
    outline = Color(0xFFDBE4DE),
    outlineVariant = Color(0xFFD9E4DB),
    error = Color(0xFFA02B24),
    onError = Color(0xFFFFFFFF),
    errorContainer = Color(0xFFF6E9E8),
    onErrorContainer = Color(0xFFA02B24),
)

private val Dark = darkColorScheme(
    primary = Color(0xFFA9D8BA),
    onPrimary = Color(0xFF16281E),
    primaryContainer = Color(0xFF293B31),
    onPrimaryContainer = Color(0xFFA9D8BA),
    secondary = Color(0xFFA9D8BA),
    onSecondary = Color(0xFF16281E),
    secondaryContainer = Color(0xFF293B31),
    onSecondaryContainer = Color(0xFFA9D8BA),
    tertiary = Color(0xFFECC47E),
    onTertiary = Color(0xFF292015),
    tertiaryContainer = Color(0xFF392F23),
    onTertiaryContainer = Color(0xFFECC47E),
    background = Color(0xFF151C19),
    onBackground = Color(0xFFEAF0EC),
    surface = Color(0xFF151C19),
    onSurface = Color(0xFFEAF0EC),
    surfaceVariant = Color(0xFF2C3831),
    onSurfaceVariant = Color(0xFFB6C5BC),
    surfaceContainerLowest = Color(0xFF202A25),
    surfaceContainerLow = Color(0xFF202A25),
    surfaceContainer = Color(0xFF202A25),
    surfaceContainerHigh = Color(0xFF202A25),
    surfaceContainerHighest = Color(0xFF202A25),
    outline = Color(0xFF3F5147),
    outlineVariant = Color(0xFF415C4C),
    error = Color(0xFFFFACA4),
    onError = Color(0xFF361611),
    errorContainer = Color(0xFF3E2420),
    onErrorContainer = Color(0xFFFFACA4),
)

private val InstrumentSans = FontFamily(
    Font(R.font.instrument_sans_regular, FontWeight.Normal),
    Font(R.font.instrument_sans_medium, FontWeight.Medium),
    Font(R.font.instrument_sans_semibold, FontWeight.SemiBold),
    Font(R.font.instrument_sans_bold, FontWeight.Bold),
)

private fun TextStyle.instrument(weight: FontWeight, tracking: Float = 0f) =
    copy(fontFamily = InstrumentSans, fontWeight = weight, letterSpacing = tracking.em)

private val Base = Typography()

// Headings are bold and slightly tightened like the WebApp's titles; body text stays regular.
private val TapNiTypography = Typography(
    displayLarge = Base.displayLarge.instrument(FontWeight.Bold, -0.04f),
    displayMedium = Base.displayMedium.instrument(FontWeight.Bold, -0.04f),
    displaySmall = Base.displaySmall.instrument(FontWeight.Bold, -0.035f),
    headlineLarge = Base.headlineLarge.instrument(FontWeight.Bold, -0.035f),
    headlineMedium = Base.headlineMedium.instrument(FontWeight.Bold, -0.03f),
    headlineSmall = Base.headlineSmall.instrument(FontWeight.Bold, -0.025f),
    titleLarge = Base.titleLarge.instrument(FontWeight.SemiBold, -0.02f),
    titleMedium = Base.titleMedium.instrument(FontWeight.SemiBold),
    titleSmall = Base.titleSmall.instrument(FontWeight.SemiBold),
    bodyLarge = Base.bodyLarge.instrument(FontWeight.Normal),
    bodyMedium = Base.bodyMedium.instrument(FontWeight.Normal),
    bodySmall = Base.bodySmall.instrument(FontWeight.Normal),
    labelLarge = Base.labelLarge.instrument(FontWeight.SemiBold).copy(fontSize = 15.sp),
    labelMedium = Base.labelMedium.instrument(FontWeight.SemiBold),
    labelSmall = Base.labelSmall.instrument(FontWeight.SemiBold),
)

private val TapNiShapes = Shapes(
    extraSmall = RoundedCornerShape(6.dp),
    small = RoundedCornerShape(8.dp),
    medium = RoundedCornerShape(12.dp),
    large = RoundedCornerShape(16.dp),
    extraLarge = RoundedCornerShape(20.dp),
)

@Composable
fun TapNiTheme(content: @Composable () -> Unit) {
    MaterialTheme(
        colorScheme = if (isSystemInDarkTheme()) Dark else Light,
        typography = TapNiTypography,
        shapes = TapNiShapes,
        content = content,
    )
}
