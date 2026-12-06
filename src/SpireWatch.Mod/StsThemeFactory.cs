using Godot;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.Fonts;

namespace SpireWatch.Mod;

internal enum StsButtonTone
{
    Neutral,
    Primary,
    Danger,
    Subtle,
    Card,
}

internal static class StsThemeFactory
{
    // 已通过 SlayTheSpire2.pck 核验的真实原生 res:// 图集路径（仅运行时引用，不随包分发）
    private const string PopupVerticalTexturePath = "res://images/atlases/ui_atlas.sprites/popup_vertical.tres";
    private const string SubmenuPanelTexturePath = "res://images/atlases/ui_atlas.sprites/submenu_panel_short.tres";
    private const string ConfirmButtonTexturePath = "res://images/atlases/ui_atlas.sprites/popup_confirm_button.tres";
    private const string CancelButtonTexturePath = "res://images/atlases/ui_atlas.sprites/popup_cancel_button.tres";
    private const string EventButtonTexturePath = "res://images/atlases/ui_atlas.sprites/event_button.tres";
    private const string ScrollTrackTexturePath = "res://images/atlases/ui_atlas.sprites/small_scrollbar_track_center.tres";
    private const string ScrollTrainTexturePath = "res://images/atlases/ui_atlas.sprites/small_scrollbar_train.tres";
    internal const string CloseIconTexturePath = "res://images/atlases/compressed_atlas.sprites/back_button_x.tres";

    // 深石板暗底 + 古铜金描边降级调色板（纯 DLL / 离线 / 版本变动兜底）
    internal static readonly Color SlateSurface = new("#18212BF5");
    internal static readonly Color SlateHeaderTint = new(0.06f, 0.09f, 0.13f, 0.36f);
    internal static readonly Color SlateCard = new("#202B38EA");
    internal static readonly Color SlateCardHover = new("#2B394BF8");
    internal static readonly Color SlateCardPressed = new("#18202CF8");
    internal static readonly Color SlateButton = new("#232F3DF2");
    internal static readonly Color SlateButtonHover = new("#314256FA");
    internal static readonly Color SlateButtonPressed = new("#18212CFA");
    internal static readonly Color SlateButtonDisabled = new("#1B212BB8");

    internal static readonly Color PrimaryFill = new("#362C1BF2");
    internal static readonly Color PrimaryHover = new("#4C3D23FA");
    internal static readonly Color PrimaryPressed = new("#292114FA");

    internal static readonly Color DangerFill = new("#3B1F23F0");
    internal static readonly Color DangerHover = new("#52282DFA");
    internal static readonly Color DangerPressed = new("#2C1619FA");

    internal static readonly Color BronzeBorder = new("#8F744C");
    internal static readonly Color BronzeBorderMuted = new("#5E4D36B8");
    internal static readonly Color DividerColor = new("#8F744C66");
    internal static readonly Color DeepShadow = new(0f, 0f, 0f, 0.55f);

    private static Font? _boldFont;
    private static Font? _regularFont;
    private static Font? _fallbackFont;

    internal static Font GetFont(FontType type)
    {
        var cached = type == FontType.Bold ? _boldFont : _regularFont;
        if (cached is not null && GodotObject.IsInstanceValid(cached))
        {
            return cached;
        }

        var loaded = TryLoadSubstituteFont(type);
        if (loaded is not null)
        {
            if (type == FontType.Bold)
            {
                _boldFont = loaded;
            }
            else
            {
                _regularFont = loaded;
            }
            return loaded;
        }

        _fallbackFont ??= new SystemFont
        {
            FontNames = ["Microsoft YaHei UI", "Microsoft YaHei", "Segoe UI"],
        };
        return _fallbackFont;
    }

    private static Font? TryLoadSubstituteFont(FontType type)
    {
        try
        {
            var language = LocManager.Instance?.Language;
            if (!string.IsNullOrEmpty(language))
            {
                var font = FontManager.GetSubstituteFont(language, type);
                if (font is not null)
                {
                    return font;
                }
            }
            return FontManager.GetSubstituteFont("zhs", type);
        }
        catch
        {
            return null;
        }
    }

    internal static Theme CreateBaseTheme()
    {
        var regular = GetFont(FontType.Regular);
        var theme = new Theme
        {
            DefaultFont = regular,
            DefaultFontSize = 15,
        };
        theme.SetColor("font_color", "Label", StsColors.cream);
        theme.SetColor("default_color", "RichTextLabel", StsColors.cream);

        var scrollTrack = TryCreateTextureBox(ScrollTrackTexturePath, 4, 4, 2, 0, new Color(0.85f, 0.88f, 0.92f, 0.72f))
            ?? new StyleBoxFlat
            {
                BgColor = new Color(0.08f, 0.11f, 0.15f, 0.6f),
                CornerRadiusTopLeft = 4,
                CornerRadiusTopRight = 4,
                CornerRadiusBottomRight = 4,
                CornerRadiusBottomLeft = 4,
                ContentMarginLeft = 3,
                ContentMarginRight = 3,
            };
        var scrollGrabber = TryCreateTextureBox(ScrollTrainTexturePath, 4, 6, 0, 0, new Color(0.95f, 0.95f, 0.95f, 0.92f))
            ?? CreateFlatBox(new Color("#5A4A33CC"), BronzeBorder, 1, 4, 0, 0);
        var scrollGrabberHover = TryCreateTextureBox(ScrollTrainTexturePath, 4, 6, 0, 0, new Color(1.18f, 1.12f, 0.96f, 1f))
            ?? CreateFlatBox(new Color("#8C724AE6"), StsColors.gold, 1, 4, 0, 0);

        theme.SetStylebox("scroll", "VScrollBar", scrollTrack);
        theme.SetStylebox("grabber", "VScrollBar", scrollGrabber);
        theme.SetStylebox("grabber_highlight", "VScrollBar", scrollGrabberHover);
        theme.SetStylebox("grabber_pressed", "VScrollBar", scrollGrabberHover);
        return theme;
    }

    internal static StyleBox CreatePopupSurfaceStyle() =>
        TryCreateTextureBox(PopupVerticalTexturePath, 34, 34, 10, 10, new Color(0.96f, 0.96f, 0.98f, 0.99f))
        ?? CreateFlatBox(SlateSurface, BronzeBorder, 2, 10, 0, 0, shadowSize: 18);

    internal static StyleBox CreateInsetSurfaceStyle(Color accentTint, int padX, int padY) =>
        TryCreateTextureBox(SubmenuPanelTexturePath, 16, 16, padX, padY, accentTint)
        ?? CreateFlatBox(new Color("#121821CC"), BronzeBorderMuted, 1, 6, padX, padY);

    internal static Texture2D? TryLoadTexture(string resourcePath)
    {
        try
        {
            if (string.IsNullOrEmpty(resourcePath) || !ResourceLoader.Exists(resourcePath))
            {
                return null;
            }
            return ResourceLoader.Load<Texture2D>(resourcePath);
        }
        catch
        {
            return null;
        }
    }

    internal static StyleBox? TryCreateTextureBox(
        string resourcePath,
        float marginX,
        float marginY,
        float padX,
        float padY,
        Color modulate)
    {
        var texture = TryLoadTexture(resourcePath);
        if (texture is null)
        {
            return null;
        }
        return new StyleBoxTexture
        {
            Texture = texture,
            ModulateColor = modulate,
            TextureMarginLeft = marginX,
            TextureMarginRight = marginX,
            TextureMarginTop = marginY,
            TextureMarginBottom = marginY,
            ContentMarginLeft = padX,
            ContentMarginRight = padX,
            ContentMarginTop = padY,
            ContentMarginBottom = padY,
            AxisStretchHorizontal = StyleBoxTexture.AxisStretchMode.Stretch,
            AxisStretchVertical = StyleBoxTexture.AxisStretchMode.Stretch,
        };
    }

    internal static StyleBoxFlat CreateFlatBox(
        Color bg,
        Color border,
        int borderWidth,
        int radius,
        int padX,
        int padY,
        int shadowSize = 0)
    {
        return new StyleBoxFlat
        {
            BgColor = bg,
            BorderColor = border,
            BorderWidthLeft = borderWidth,
            BorderWidthTop = borderWidth,
            BorderWidthRight = borderWidth,
            BorderWidthBottom = borderWidth,
            CornerRadiusTopLeft = radius,
            CornerRadiusTopRight = radius,
            CornerRadiusBottomRight = radius,
            CornerRadiusBottomLeft = radius,
            ContentMarginLeft = padX,
            ContentMarginRight = padX,
            ContentMarginTop = padY,
            ContentMarginBottom = padY,
            ShadowColor = shadowSize > 0 ? DeepShadow : StsColors.transparentBlack,
            ShadowSize = shadowSize,
            ShadowOffset = shadowSize > 0 ? new Vector2(0, 4) : Vector2.Zero,
        };
    }

    internal static Label CreateLabel(
        string text,
        FontType fontType,
        int fontSize,
        Color color,
        int outlineSize = 3,
        Color? outlineColor = null)
    {
        var label = new Label
        {
            Text = text,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        ApplyLabelTypography(label, fontType, fontSize, color, outlineSize, outlineColor);
        return label;
    }

    internal static void ApplyLabelTypography(
        Label label,
        FontType fontType,
        int fontSize,
        Color color,
        int outlineSize = 3,
        Color? outlineColor = null)
    {
        label.AddThemeFontOverride("font", GetFont(fontType));
        label.AddThemeFontSizeOverride("font_size", fontSize);
        label.AddThemeColorOverride("font_color", color);
        label.AddThemeConstantOverride("outline_size", outlineSize);
        label.AddThemeColorOverride("font_outline_color", outlineColor ?? StsColors.ninetyPercentBlack);
        label.AddThemeColorOverride("font_shadow_color", StsColors.halfTransparentBlack);
        label.AddThemeConstantOverride("shadow_offset_x", 1);
        label.AddThemeConstantOverride("shadow_offset_y", 2);
    }

    internal static RichTextLabel CreateRichText(int fontSize, Color? defaultColor = null, bool fitContent = true)
    {
        var rtl = new RichTextLabel
        {
            BbcodeEnabled = true,
            FitContent = fitContent,
            ScrollActive = false,
            SelectionEnabled = false,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        };
        rtl.AddThemeFontOverride("normal_font", GetFont(FontType.Regular));
        rtl.AddThemeFontOverride("bold_font", GetFont(FontType.Bold));
        rtl.AddThemeFontSizeOverride("normal_font_size", fontSize);
        rtl.AddThemeFontSizeOverride("bold_font_size", fontSize);
        rtl.AddThemeColorOverride("default_color", defaultColor ?? StsColors.cream);
        rtl.AddThemeColorOverride("font_outline_color", StsColors.ninetyPercentBlack);
        rtl.AddThemeConstantOverride("outline_size", 2);
        rtl.AddThemeColorOverride("font_shadow_color", StsColors.halfTransparentBlack);
        rtl.AddThemeConstantOverride("shadow_offset_x", 1);
        rtl.AddThemeConstantOverride("shadow_offset_y", 1);
        return rtl;
    }

    internal static Button CreateButton(
        string text,
        StsButtonTone tone = StsButtonTone.Neutral,
        int fontSize = 15,
        Vector2? minSize = null,
        int padX = 14,
        int padY = 7,
        bool animateScale = true)
    {
        var button = new Button
        {
            Text = text,
            FocusMode = Control.FocusModeEnum.None,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand,
            CustomMinimumSize = minSize ?? new Vector2(0, 38),
        };
        ApplyButtonStyle(button, tone, fontSize, padX, padY);
        if (animateScale)
        {
            AttachButtonMotion(button);
        }
        return button;
    }

    internal static void ApplyButtonStyle(Button button, StsButtonTone tone, int fontSize = 15, int padX = 14, int padY = 7, Color? normalTintOverride = null)
    {
        var (texturePath, texMarginX, texMarginY, normalTint, hoverTint, pressedTint, textColor) = tone switch
        {
            StsButtonTone.Primary => (ConfirmButtonTexturePath, 18f, 12f,
                new Color(1f, 0.98f, 0.92f, 1f), new Color(1.22f, 1.18f, 1.08f, 1f), new Color(0.84f, 0.82f, 0.78f, 1f), StsColors.cream),
            StsButtonTone.Danger => (CancelButtonTexturePath, 18f, 12f,
                new Color(1f, 0.94f, 0.94f, 1f), new Color(1.22f, 1.10f, 1.10f, 1f), new Color(0.82f, 0.78f, 0.78f, 1f), StsColors.cream),
            StsButtonTone.Subtle => (EventButtonTexturePath, 20f, 10f,
                new Color(0.80f, 0.84f, 0.90f, 0.92f), new Color(1.06f, 1.08f, 1.12f, 1f), new Color(0.72f, 0.76f, 0.82f, 1f), StsColors.cream),
            StsButtonTone.Card => (EventButtonTexturePath, 22f, 12f,
                new Color(0.94f, 0.97f, 1.00f, 0.98f), new Color(1.18f, 1.16f, 1.10f, 1f), new Color(0.82f, 0.86f, 0.90f, 1f), StsColors.cream),
            _ => (EventButtonTexturePath, 20f, 10f,
                new Color(0.94f, 0.96f, 1.00f, 0.98f), new Color(1.18f, 1.15f, 1.08f, 1f), new Color(0.80f, 0.84f, 0.88f, 1f), StsColors.cream),
        };

        var effectiveNormalTint = normalTintOverride ?? normalTint;
        var texNormal = TryCreateTextureBox(texturePath, texMarginX, texMarginY, padX, padY, effectiveNormalTint);
        if (texNormal is not null)
        {
            button.AddThemeStyleboxOverride("normal", texNormal);
            button.AddThemeStyleboxOverride("hover", TryCreateTextureBox(texturePath, texMarginX, texMarginY, padX, padY, hoverTint)!);
            button.AddThemeStyleboxOverride("pressed", TryCreateTextureBox(texturePath, texMarginX, texMarginY, padX, padY, pressedTint)!);
            button.AddThemeStyleboxOverride("disabled", TryCreateTextureBox(texturePath, texMarginX, texMarginY, padX, padY, StsColors.disabledTopBarButton)!);
        }
        else
        {
            var (normalBg, hoverBg, pressedBg, border, hoverBorder) = tone switch
            {
                StsButtonTone.Primary => (PrimaryFill, PrimaryHover, PrimaryPressed, StsColors.gold, StsColors.yellow),
                StsButtonTone.Danger => (DangerFill, DangerHover, DangerPressed, StsColors.disabledRed, StsColors.red),
                StsButtonTone.Subtle => (new Color(0.14f, 0.18f, 0.24f, 0.85f), SlateButtonHover, SlateButtonPressed, BronzeBorderMuted, StsColors.gold),
                StsButtonTone.Card => (SlateCard, SlateCardHover, SlateCardPressed, BronzeBorderMuted, StsColors.gold),
                _ => (SlateButton, SlateButtonHover, SlateButtonPressed, BronzeBorder, StsColors.gold),
            };
            var radius = tone == StsButtonTone.Card ? 7 : 6;
            var borderWidth = tone == StsButtonTone.Primary ? 2 : 1;
            button.AddThemeStyleboxOverride("normal", CreateFlatBox(normalBg, border, borderWidth, radius, padX, padY, shadowSize: 3));
            button.AddThemeStyleboxOverride("hover", CreateFlatBox(hoverBg, hoverBorder, Math.Max(borderWidth, 2), radius, padX, padY, shadowSize: 5));
            button.AddThemeStyleboxOverride("pressed", CreateFlatBox(pressedBg, hoverBorder, borderWidth, radius, padX, padY));
            button.AddThemeStyleboxOverride("disabled", CreateFlatBox(SlateButtonDisabled, BronzeBorderMuted, 1, radius, padX, padY));
        }

        button.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
        button.AddThemeFontOverride("font", GetFont(FontType.Bold));
        button.AddThemeFontSizeOverride("font_size", fontSize);
        button.AddThemeColorOverride("font_color", textColor);
        button.AddThemeColorOverride("font_hover_color", tone == StsButtonTone.Danger ? StsColors.cream : StsColors.gold);
        button.AddThemeColorOverride("font_pressed_color", StsColors.gold);
        button.AddThemeColorOverride("font_disabled_color", StsColors.disabledTextForPotionPopup);
        button.AddThemeConstantOverride("outline_size", 3);
        button.AddThemeColorOverride("font_outline_color", StsColors.ninetyPercentBlack);
    }

    internal static void AttachButtonMotion(Control control, float hoverScale = 1.035f, float pressScale = 0.965f)
    {
        Tween? tween = null;
        var hovered = false;

        void SyncPivot() => control.PivotOffset = control.Size * 0.5f;

        void AnimateTo(float targetScale, float duration)
        {
            if (!GodotObject.IsInstanceValid(control) || !control.IsInsideTree())
            {
                return;
            }
            SyncPivot();
            tween?.Kill();
            tween = control.CreateTween();
            tween.TweenProperty(control, "scale", Vector2.One * targetScale, duration)
                .SetEase(Tween.EaseType.Out)
                .SetTrans(Tween.TransitionType.Expo);
        }

        control.Resized += SyncPivot;
        control.MouseEntered += () =>
        {
            if (control is BaseButton { Disabled: true })
            {
                return;
            }
            hovered = true;
            AnimateTo(hoverScale, 0.05f);
        };
        control.MouseExited += () =>
        {
            hovered = false;
            AnimateTo(1f, 0.25f);
        };
        if (control is BaseButton baseButton)
        {
            baseButton.ButtonDown += () =>
            {
                if (!baseButton.Disabled)
                {
                    AnimateTo(pressScale, 0.06f);
                }
            };
            baseButton.ButtonUp += () => AnimateTo(hovered && !baseButton.Disabled ? hoverScale : 1f, 0.08f);
        }
        control.TreeExiting += () => tween?.Kill();
    }

    internal static Control CreateDivider() =>
        new ColorRect
        {
            Color = DividerColor,
            CustomMinimumSize = new Vector2(0, 1),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };

    internal static string EscapeBbcode(string text) =>
        text.Replace("[", "[lb]").Replace("]", "[rb]");
}
