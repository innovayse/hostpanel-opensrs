using System.Text.Json;
using System.Text.Json.Serialization;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Manifest;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.OpenSrs.Application;
using Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Tests;

/// <summary>The shipped <c>plugin.json</c>: it must read as the SDK's manifest and agree with the code.</summary>
public sealed class PluginManifestTests
{
    /// <summary>The settings the admin enters, which the host turns into the account of each call.</summary>
    private static readonly string[] ExpectedSettings = ["username", "api_key", "api_url", "test_mode"];

    /// <summary>
    /// Reads the manifest the way the SDK types describe it: camelCase names, enum names in any case.
    /// </summary>
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    /// <summary>Loads the manifest copied next to the test assembly.</summary>
    /// <returns>The manifest.</returns>
    private static PluginManifest Load()
    {
        return JsonSerializer.Deserialize<PluginManifest>(RepositoryFiles.ManifestText(), Options)
            ?? throw new InvalidOperationException("The manifest is empty.");
    }

    /// <summary>The manifest declares version 2, a registrar plugin, and the id the plugin class carries.</summary>
    [Fact]
    public void Manifest_Read_DeclaresAV2RegistrarPlugin()
    {
        var manifest = Load();

        Assert.Equal(2, manifest.ManifestVersion);
        Assert.Equal(PluginType.Registrar, manifest.Type);
        Assert.Equal(OpenSrsRegistrarPlugin.PluginId, manifest.Id);
        Assert.Matches("^[a-z0-9-]{1,64}$", manifest.Id);
        Assert.Equal("1.0", manifest.SdkVersion);
        Assert.True(manifest.ShowInIntegrations);
    }

    /// <summary>
    /// The capabilities are exactly the interfaces the class implements: the operations, and none of the optional ones.
    /// </summary>
    [Fact]
    public void Manifest_Capabilities_AgreeWithTheInterfacesTheClassImplements()
    {
        var type = typeof(OpenSrsRegistrarPlugin);
        var implemented = new List<string>();
        if (typeof(IRegistrarOperationsPlugin).IsAssignableFrom(type))
        {
            implemented.Add(PluginCapabilities.RegistrarOperations);
        }

        if (typeof(IRegistrarDomainListPlugin).IsAssignableFrom(type))
        {
            implemented.Add(PluginCapabilities.RegistrarDomainList);
        }

        if (typeof(IRegistrarSuggestionsPlugin).IsAssignableFrom(type))
        {
            implemented.Add(PluginCapabilities.RegistrarSuggestions);
        }

        if (typeof(IRegistrarEmailForwardingPlugin).IsAssignableFrom(type))
        {
            implemented.Add(PluginCapabilities.RegistrarEmailForwarding);
        }

        if (typeof(IRegistrarDnsManagementPlugin).IsAssignableFrom(type))
        {
            implemented.Add(PluginCapabilities.RegistrarDnsManagement);
        }

        if (typeof(IRegistrarWhoisPlugin).IsAssignableFrom(type))
        {
            implemented.Add(PluginCapabilities.RegistrarWhois);
        }

        Assert.Equal(
            implemented.OrderBy(name => name, StringComparer.Ordinal),
            Load().Capabilities.OrderBy(name => name, StringComparer.Ordinal));
    }

    /// <summary>The plugin compiles against the SDK major the host requires.</summary>
    [Fact]
    public void Plugin_Assembly_IsBuiltAgainstSdkThree()
    {
        var sdk = typeof(
            OpenSrsRegistrarPlugin).Assembly.GetReferencedAssemblies().Single(name => name.Name == "Hostpanel.Sdk");

        Assert.Equal(3, sdk.Version?.Major);
    }

    /// <summary>The entry point names the plugin class, and that class is a registrar plugin.</summary>
    [Fact]
    public void Manifest_EntryPoint_IsTheRegistrarPlugin()
    {
        var type = typeof(OpenSrsRegistrarPlugin).Assembly.GetType(Load().EntryPoint);

        Assert.Equal(typeof(OpenSrsRegistrarPlugin), type);
        Assert.True(typeof(IRegistrarPlugin).IsAssignableFrom(type));
    }

    /// <summary>The manifest version equals the assembly version, so a release cannot ship a stale manifest.</summary>
    [Fact]
    public void Manifest_Version_MatchesTheAssembly()
    {
        var assemblyVersion = typeof(OpenSrsRegistrarPlugin).Assembly.GetName().Version
            ?? throw new InvalidOperationException("The assembly has no version.");

        Assert.Equal(
            Version.Parse(Load().Version),
            new Version(assemblyVersion.Major, assemblyVersion.Minor, assemblyVersion.Build));
    }

    /// <summary>
    /// The settings are typed: the key is a secret, the address is a URL, the test mode is a boolean, and the two
    /// credentials are required.
    /// </summary>
    [Fact]
    public void Manifest_Settings_AreTyped()
    {
        var settings = Load().GetSettings().ToDictionary(setting => setting.Key);

        Assert.Equal(
            ExpectedSettings.OrderBy(key => key, StringComparer.Ordinal),
            settings.Keys.OrderBy(key => key, StringComparer.Ordinal));
        Assert.Equal(PluginSettingType.Text, settings["username"].Type);
        Assert.True(settings["username"].Required);
        Assert.Equal(PluginSettingType.Secret, settings["api_key"].Type);
        Assert.True(settings["api_key"].Required);
        Assert.Equal(PluginSettingType.Url, settings["api_url"].Type);
        Assert.False(settings["api_url"].Required);
        Assert.Equal(PluginSettingType.Boolean, settings["test_mode"].Type);
        Assert.Equal("false", settings["test_mode"].Default);
    }

    /// <summary>
    /// The settings declare which member of the connection each one fills, so the host builds the connection from
    /// them whatever they are called.
    /// </summary>
    [Fact]
    public void Manifest_DeclaresTheConnectionRoleOfEverySetting()
    {
        var roles = Load().GetSettings().ToDictionary(setting => setting.Key, setting => setting.ConnectionRole);

        Assert.Equal(RegistrarConnectionRole.AccountName, roles["username"]);
        Assert.Equal(RegistrarConnectionRole.ApiKey, roles["api_key"]);
        Assert.Equal(RegistrarConnectionRole.ApiUrl, roles["api_url"]);
        Assert.Equal(RegistrarConnectionRole.TestMode, roles["test_mode"]);
        Assert.Equal(4, roles.Count);
    }

    /// <summary>English, Russian and Armenian define the same keys, none of them empty.</summary>
    [Fact]
    public void Manifest_Locales_DefineTheSameTextKeysInEveryLanguage()
    {
        var locales = Load().Locales;

        Assert.Equal(new[] { "en", "hy", "ru" }, locales.Keys.OrderBy(key => key, StringComparer.Ordinal));
        foreach (var (name, texts) in locales)
        {
            Assert.Equal(
                locales["en"].Keys.OrderBy(key => key, StringComparer.Ordinal),
                texts.Keys.OrderBy(key => key, StringComparer.Ordinal));
            Assert.All(
                texts.Values,
                text => Assert.False(string.IsNullOrWhiteSpace(text), $"A text of locale {name} is empty."));
        }
    }

    /// <summary>Every label and description of a setting is a text key that exists in the English locale.</summary>
    [Fact]
    public void Manifest_SettingTexts_AreKeysOfTheEnglishLocale()
    {
        var manifest = Load();

        foreach (var setting in manifest.GetSettings())
        {
            Assert.Contains(setting.Label, manifest.Locales["en"].Keys);
            Assert.NotNull(setting.Description);
            Assert.Contains(setting.Description, manifest.Locales["en"].Keys);
        }
    }

    /// <summary>The plugin sends nothing to a browser, so the manifest lists no external origin and no route.</summary>
    [Fact]
    public void Manifest_OriginsAndRoutes_AreNotDeclared()
    {
        var manifest = Load();

        Assert.Empty(manifest.ExternalOrigins);
        Assert.Empty(manifest.Api.Callbacks);
        Assert.Empty(manifest.Api.Client);
        Assert.Empty(manifest.Api.Admin);
    }

    /// <summary>
    /// The manifest names an icon inside the package, a hex colour for the fallback block, and the icon file ships and
    /// is a plain SVG: an <c>svg</c> root, no script, no event handler and no reference outside the document.
    /// </summary>
    [Fact]
    public void Manifest_Icon_IsAPlainSvgInsideThePackage()
    {
        using var manifest = RepositoryFiles.ManifestJson();
        var icon = manifest.RootElement.GetProperty("icon").GetString();

        Assert.Equal("assets/icon.svg", icon);
        Assert.NotNull(icon);
        Assert.Matches("^#[0-9a-fA-F]{6}$", manifest.RootElement.GetProperty("color").GetString());

        var path = RepositoryFiles.ProjectFile(icon.Split('/'));
        Assert.True(File.Exists(path), "The icon named by plugin.json must exist beside the manifest.");

        // XDocument.Load refuses nothing by itself, so the document type is checked too: an icon has none.
        var document = System.Xml.Linq.XDocument.Load(path);
        Assert.Null(document.DocumentType);
        var root = document.Root ?? throw new InvalidOperationException("The icon has no root.");
        Assert.Equal("svg", root.Name.LocalName);
        Assert.Equal("http://www.w3.org/2000/svg", root.Name.NamespaceName);

        var forbidden = new[]
        {
            "script", "foreignObject", "iframe", "object", "embed", "image", "a", "animate", "set",
        };
        foreach (var element in root.DescendantsAndSelf())
        {
            Assert.DoesNotContain(element.Name.LocalName, forbidden);

            foreach (var attribute in element.Attributes())
            {
                Assert.False(
                    attribute.Name.LocalName.StartsWith("on", StringComparison.OrdinalIgnoreCase),
                    $"Event handler {attribute.Name.LocalName} is not allowed.");

                if (attribute.Name.LocalName.Equals("href", StringComparison.OrdinalIgnoreCase))
                {
                    Assert.StartsWith("#", attribute.Value);
                }

                if (attribute.Name.LocalName != "xmlns"
                    && attribute.Name.NamespaceName != "http://www.w3.org/2000/xmlns/")
                {
                    Assert.DoesNotContain("javascript:", attribute.Value, StringComparison.OrdinalIgnoreCase);
                    Assert.DoesNotContain("http:", attribute.Value, StringComparison.OrdinalIgnoreCase);
                    Assert.DoesNotContain("https:", attribute.Value, StringComparison.OrdinalIgnoreCase);
                    Assert.DoesNotContain("data:", attribute.Value, StringComparison.OrdinalIgnoreCase);
                }
            }
        }
    }
}
