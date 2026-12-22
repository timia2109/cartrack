using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using Xunit;

namespace CarTrack.IntegrationTests;

public sealed class KeycloakFixture : IAsyncLifetime
{
    public const string Realm = "cartrack-test";
    public const string ClientId = "cartrack-tests";
    public const string NoAudienceClientId = "cartrack-no-audience";
    public const string PublicUrl = "https://cartrack.example.invalid";
    public const string DevelopmentPublicUrl = "http://127.0.0.1:8080";
    private const string AdminUsername = "fixture-bootstrap";
    private readonly string developmentPublicUrl;

    public KeycloakFixture() : this(DevelopmentPublicUrl) { }

    internal KeycloakFixture(string developmentPublicUrl) => this.developmentPublicUrl = developmentPublicUrl;
    private readonly string adminPassword = Guid.NewGuid().ToString("N");
    private X509Certificate2 certificate = null!;
    private IContainer container = null!;

    public string UserPassword { get; } = Guid.NewGuid().ToString("N");
    public string ClientSecret { get; } = Guid.NewGuid().ToString("N");
    public string Authority => $"{Server}realms/{Realm}";
    private Uri Server => new($"https://127.0.0.1:{container.GetMappedPublicPort(8443)}/");

    public async ValueTask InitializeAsync()
    {
        var json = JsonSerializer.SerializeToUtf8Bytes(CreateRealm());
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=CarTrack isolated Keycloak test", key,
            HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var names = new SubjectAlternativeNameBuilder();
        names.AddIpAddress(IPAddress.Loopback);
        request.CertificateExtensions.Add(names.Build());
        certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-5), DateTimeOffset.UtcNow.AddHours(2));
        container = new ContainerBuilder("quay.io/keycloak/keycloak:26.8.3")
            .WithEnvironment("KC_BOOTSTRAP_ADMIN_USERNAME", AdminUsername)
            .WithEnvironment("KC_BOOTSTRAP_ADMIN_PASSWORD", adminPassword)
            .WithEnvironment("JAVA_OPTS_APPEND", "-Xms128m -Xmx768m")
            .WithPortBinding(8080, true)
            .WithPortBinding(8443, true)
            .WithResourceMapping(json, FilePath.Of("/opt/keycloak/data/import/cartrack-test-realm.json"))
            .WithResourceMapping(Encoding.UTF8.GetBytes(certificate.ExportCertificatePem()), FilePath.Of("/tmp/cartrack-cert.pem"))
            .WithResourceMapping(Encoding.UTF8.GetBytes(key.ExportPkcs8PrivateKeyPem()), FilePath.Of("/tmp/cartrack-key.pem"))
            .WithCommand("start-dev", "--import-realm", "--https-certificate-file=/tmp/cartrack-cert.pem",
                "--https-certificate-key-file=/tmp/cartrack-key.pem")
            .WithWaitStrategy(Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(request => request
                .ForPort(8080).ForPath($"/realms/{Realm}/.well-known/openid-configuration"),
                strategy => strategy.WithTimeout(TimeSpan.FromMinutes(3))))
            .Build();
        await container.StartAsync(TestContext.Current.CancellationToken);
    }

    public HttpClientHandler CreateHandler() => new()
    {
        AllowAutoRedirect = false,
        ServerCertificateCustomValidationCallback = (request, presented, _, errors) =>
            request.RequestUri?.GetLeftPart(UriPartial.Authority) == Server.GetLeftPart(UriPartial.Authority) &&
            presented is not null && presented.GetCertHashString(HashAlgorithmName.SHA256) ==
            certificate.GetCertHashString(HashAlgorithmName.SHA256) &&
            (errors & ~SslPolicyErrors.RemoteCertificateChainErrors) == SslPolicyErrors.None,
    };

    public async Task SetClientRoleAsync(string username, string roleName, bool assigned, CancellationToken cancellationToken)
    {
        using var admin = await AdminClientAsync(cancellationToken);
        var user = await FindUserAsync(admin, username, cancellationToken);
        var clients = await admin.GetFromJsonAsync<JsonElement[]>(
            $"admin/realms/{Realm}/clients?clientId={ClientId}", cancellationToken);
        var clientId = clients!.Single().GetProperty("id").GetString();
        var role = await admin.GetFromJsonAsync<JsonElement>(
            $"admin/realms/{Realm}/clients/{clientId}/roles/{roleName}", cancellationToken);

        var userId = user.GetProperty("id").GetString();
        using var request = new HttpRequestMessage(assigned ? HttpMethod.Post : HttpMethod.Delete,
            $"admin/realms/{Realm}/users/{userId}/role-mappings/clients/{clientId}")
        {
            Content = JsonContent.Create(new[] { role }),
        };
        using var response = await admin.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
    }

    public async Task SetEnabledAsync(string username, bool enabled, CancellationToken cancellationToken)
    {
        using var admin = await AdminClientAsync(cancellationToken);
        var representation = await FindUserAsync(admin, username, cancellationToken);
        var user = JsonNode.Parse(representation.GetRawText())!.AsObject();
        user["enabled"] = enabled;
        using var response = await admin.PutAsJsonAsync($"admin/realms/{Realm}/users/{user["id"]}", user, cancellationToken);
        response.EnsureSuccessStatusCode();
    }

    private static async Task<JsonElement> FindUserAsync(HttpClient admin, string username, CancellationToken cancellationToken)
    {
        var users = await admin.GetFromJsonAsync<JsonElement[]>(
            $"admin/realms/{Realm}/users?username={Uri.EscapeDataString(username)}&exact=true", cancellationToken);
        return users!.Single();
    }

    private async Task<HttpClient> AdminClientAsync(CancellationToken cancellationToken)
    {
        var client = new HttpClient(CreateHandler()) { BaseAddress = Server };
        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "password",
            ["client_id"] = "admin-cli",
            ["username"] = AdminUsername,
            ["password"] = adminPassword,
        });
        using var response = await client.PostAsync("realms/master/protocol/openid-connect/token", form, cancellationToken);
        response.EnsureSuccessStatusCode();
        var token = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.GetProperty("access_token").GetString());
        return client;
    }

    private object CreateRealm() => new
    {
        realm = Realm,
        enabled = true,
        sslRequired = "none",
        registrationAllowed = false,
        revokeRefreshToken = true,
        refreshTokenMaxReuse = 0,
        roles = new
        {
            realm = new[] { new { name = "user" } },
            client = new Dictionary<string, object[]>
            {
                [ClientId] = [new { name = "user" }, new { name = "admin" }, new { name = "driver" }, new { name = "operator" }],
                [NoAudienceClientId] = [new { name = "user" }],
                ["other-app"] = [new { name = "user" }],
            },
        },
        clients = new object[]
        {
            new
            {
                clientId = ClientId,
                secret = ClientSecret,
                publicClient = false,
                protocol = "openid-connect",
                standardFlowEnabled = true,
                directAccessGrantsEnabled = false,
                redirectUris = new[] { $"{PublicUrl}/signin-oidc", $"{developmentPublicUrl}/signin-oidc" },
                attributes = new Dictionary<string, string>
                {
                    ["pkce.code.challenge.method"] = "S256",
                    ["post.logout.redirect.uris"] = $"{PublicUrl}/signout-callback-oidc##{developmentPublicUrl}/signout-callback-oidc",
                },
                protocolMappers = new[]
                {
                    new
                    {
                        name = "cartrack-audience",
                        protocol = "openid-connect",
                        protocolMapper = "oidc-audience-mapper",
                        config = new Dictionary<string, string>
                        {
                            ["included.client.audience"] = ClientId,
                            ["access.token.claim"] = "true",
                            ["id.token.claim"] = "false",
                        },
                    },
                },
            },
            new
            {
                clientId = NoAudienceClientId,
                secret = ClientSecret,
                publicClient = false,
                protocol = "openid-connect",
                standardFlowEnabled = true,
                directAccessGrantsEnabled = false,
                redirectUris = new[] { $"{PublicUrl}/signin-oidc" },
                defaultClientScopes = new[] { "profile" },
                attributes = new Dictionary<string, string> { ["pkce.code.challenge.method"] = "S256" },
                protocolMappers = new[]
                {
                    new
                    {
                        name = "client-roles-without-audience",
                        protocol = "openid-connect",
                        protocolMapper = "oidc-usermodel-client-role-mapper",
                        config = new Dictionary<string, string>
                        {
                            ["usermodel.clientRoleMapping.clientId"] = NoAudienceClientId,
                            ["claim.name"] = $"resource_access.{NoAudienceClientId}.roles",
                            ["jsonType.label"] = "String",
                            ["multivalued"] = "true",
                            ["access.token.claim"] = "true",
                            ["id.token.claim"] = "false",
                        },
                    },
                },
            },
            new { clientId = "other-app", protocol = "openid-connect", publicClient = true },
        },
        users = new[]
        {
            CreateUser("basic", ["user"]),
            CreateUser("administrator", ["user", "admin"]),
            CreateUser("admin-only", ["admin"]),
            CreateUser("realm-user", [], ["user"]),
            CreateUser("other-user", [], otherRoles: ["user"]),
            CreateUser("no-role", []),
            CreateUser("revocable", ["user", "admin"]),
            CreateUser("deactivatable", ["user"]),
            CreateUser("logout-user", ["user"]),
            CreateUser("parallel-user", ["user"]),
            CreateUser("sharing-driver", ["user"]),
            CreateUser("sharing-pending", ["user"]),
            CreateUser("alternate-roles", ["driver", "operator"]),
            CreateUser("no-audience", [], noAudienceRoles: ["user"]),
        },
    };

    private object CreateUser(string username, string[] roles, string[]? realmRoles = null, string[]? otherRoles = null,
        string[]? noAudienceRoles = null) => new
    {
        username,
        enabled = true,
        firstName = "Fictional",
        lastName = username,
        email = $"{username}@example.invalid",
        emailVerified = true,
        credentials = new[] { new { type = "password", value = UserPassword, temporary = false } },
        realmRoles = realmRoles ?? [],
        clientRoles = new Dictionary<string, string[]>
        {
            [ClientId] = roles, ["other-app"] = otherRoles ?? [], [NoAudienceClientId] = noAudienceRoles ?? [],
        },
    };

    public async ValueTask DisposeAsync()
    {
        await container.DisposeAsync();
        certificate.Dispose();
    }
}
