using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;

namespace PhotoSorter.Core.Localization;

/// <summary>
/// Holds the active <see cref="UiTexts"/>. A static instance rather than a DI service because XAML
/// binds to it directly; views update live since <see cref="Texts"/> raises PropertyChanged.
/// </summary>
public sealed partial class Localizer : ObservableObject
{
    public static Localizer Instance { get; } = new();

    public static IReadOnlyList<UiTexts> Languages { get; } = [UiTexts.German, UiTexts.English];

    [ObservableProperty]
    private UiTexts _texts = UiTexts.German;

    private Localizer()
    {
    }

    /// <summary>
    /// The language for a stored setting. Without a (known) stored language, German systems get
    /// German and all others English.
    /// </summary>
    public static UiTexts Resolve(string? languageCode, CultureInfo systemCulture) =>
        Languages.FirstOrDefault(texts => texts.LanguageCode == languageCode)
        ?? (systemCulture.TwoLetterISOLanguageName == UiTexts.German.LanguageCode ? UiTexts.German : UiTexts.English);
}
