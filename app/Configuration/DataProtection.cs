using System.Security.Cryptography;
using System.Text;
using System.Xml.Linq;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.AuthenticatedEncryption.ConfigurationModel;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.Repositories;

namespace Amichiamoci.App.Configuration;

public static class DataProtectionSetup
{
    private const int MinimumSecretLength = 32;

    /// <summary>
    /// Gives every instance the same keys, so a cookie or form issued by one is accepted by the others.
    /// The first secret protects new data and the following ones only read data issued before a rotation.
    /// </summary>
    public static void AddSharedDataProtection(this IServiceCollection services, IConfiguration configuration)
    {
        var secrets = configuration.GetSection("DataProtection:Secrets").Get<string[]>() ?? [];
        if (secrets.Length == 0 || secrets.Any(secret => secret.Trim().Length < MinimumSecretLength))
        {
            throw new InvalidOperationException(
                $"Set DataProtection:Secrets to one or more random values of at least {MinimumSecretLength} characters.");
        }

        services
            .AddDataProtection()
            .SetApplicationName("Amichiamoci.App")
            .DisableAutomaticKeyGeneration();
        services.Configure<KeyManagementOptions>(options => options.XmlRepository = new SharedKeyRepository(secrets));
    }
}

/// <summary>Derives a fixed key ring from the configured secrets instead of storing generated keys.</summary>
public sealed class SharedKeyRepository(string[] secrets) : IXmlRepository
{
    private static readonly DateTimeOffset NeverExpires = new(9999, 1, 1, 0, 0, 0, TimeSpan.Zero);

    public IReadOnlyCollection<XElement> GetAllElements() => [.. secrets.Select(CreateKey)];

    public void StoreElement(XElement element, string friendlyName) =>
        throw new NotSupportedException("Data Protection keys come from the configuration.");

    private XElement CreateKey(string secret, int position)
    {
        var descriptor = new AuthenticatedEncryptorDescriptor(
            new AuthenticatedEncryptorConfiguration(),
            new Secret(Derive(secret, "master key", 64))).ExportToXml();

        // Data Protection encrypts with the most recently activated key.
        var activation = DateTimeOffset.UnixEpoch.AddDays(secrets.Length - position);
        return new XElement("key",
            new XAttribute("id", new Guid(Derive(secret, "key identifier", 16))),
            new XAttribute("version", 1),
            new XElement("creationDate", activation),
            new XElement("activationDate", activation),
            new XElement("expirationDate", NeverExpires),
            new XElement("descriptor",
                new XAttribute("deserializerType", descriptor.DeserializerType.AssemblyQualifiedName!),
                descriptor.SerializedDescriptorElement));
    }

    private static byte[] Derive(string secret, string purpose, int length) =>
        HKDF.DeriveKey(HashAlgorithmName.SHA256, Encoding.UTF8.GetBytes(secret.Trim()), length,
            info: Encoding.UTF8.GetBytes($"Amichiamoci.App {purpose}"));
}
