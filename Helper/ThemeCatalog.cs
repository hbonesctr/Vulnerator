using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Media;
using ControlzEx.Theming;
using MahApps.Metro.Theming;

namespace Vulnerator.Helper
{
    /// <summary>
    /// The base themes offered on the Theme page: "Dark" and "Light" from MahApps.Metro, and Vulnerator's own.
    /// </summary>
    public static class ThemeCatalog
    {
        /// <summary>Vulnerator's own base themes, and the file in View/Theme with their colors.</summary>
        private static readonly Dictionary<string, string> CustomThemes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "Black and White", "BlackAndWhite" },
            { "PowerShell", "PowerShellDark" }
        };

        public static List<string> BaseThemes => new[] { "Dark", "Light" }.Concat(CustomThemes.Keys).ToList();

        /// <summary>The theme for a base theme and an accent color; null if there is none. Call on the main thread.</summary>
        public static Theme Get(string baseTheme, string accent)
        {
            // Registers the MahApps themes, in case no MahApps window has been created yet.
            MahAppsLibraryThemeProvider provider = MahAppsLibraryThemeProvider.DefaultInstance;
            Theme theme = ThemeManager.Current.GetTheme($"{baseTheme}.{accent}");
            if (theme != null || baseTheme == null || !CustomThemes.ContainsKey(baseTheme))
            { return theme; }
            LibraryTheme libraryTheme = Build(provider, baseTheme, accent);
            return libraryTheme == null ? null : ThemeManager.Current.AddTheme(new Theme(libraryTheme));
        }

        /// <summary>Fills the MahApps theme template with the "Dark" colors, the custom theme's changes and the accent color.</summary>
        private static LibraryTheme Build(MahAppsLibraryThemeProvider provider, string baseTheme, string accent)
        {
            ThemeGenerator.ThemeGeneratorParameters parameters =
                ThemeGenerator.Current.GetParametersFromString(provider.GetThemeGeneratorParametersContent());
            ThemeGenerator.ThemeGeneratorColorScheme colorScheme =
                parameters.ColorSchemes.FirstOrDefault(x => x.Name.Equals(accent, StringComparison.OrdinalIgnoreCase));
            if (colorScheme == null)
            { return null; }

            string name = CustomThemes.Keys.First(x => x.Equals(baseTheme, StringComparison.OrdinalIgnoreCase));
            Dictionary<string, string> baseColors = parameters.BaseColorSchemes.First(x => x.Name == ThemeManager.BaseColorDark).Values;
            ResourceDictionary changes = new ResourceDictionary
            { Source = new Uri($"pack://application:,,,/Vulnerator;component/View/Theme/{CustomThemes[name]}.xaml") };
            foreach (string key in changes.Keys)
            { baseColors[key] = ((Color)changes[key]).ToString(); }

            string xaml = ThemeGenerator.Current.GenerateColorSchemeFileContent(
                provider.GetThemeTemplateContent(), $"{name}.{colorScheme.Name}", $"{colorScheme.Name} ({name})", name,
                colorScheme.Name, colorScheme.Name, false, colorScheme.Values, baseColors, parameters.DefaultValues);
            xaml = provider.PrepareXamlContent(RuntimeThemeGenerator.Current, xaml, null);
            return new LibraryTheme((ResourceDictionary)XamlReader.Parse(xaml), provider);
        }
    }
}
