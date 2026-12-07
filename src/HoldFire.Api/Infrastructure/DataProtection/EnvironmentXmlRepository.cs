using System.Xml;
using System.Xml.Linq;
using Microsoft.AspNetCore.DataProtection.Repositories;

namespace HoldFire.Api.Infrastructure.DataProtection;

/// <summary>
/// Read-only Data Protection key repository (ADR 0002). The host injects the key ring from its secret store as
/// configuration; the app never writes keys, so it needs no cloud SDK and no write access to the secret store.
/// A missing or empty ring loads no keys (the key ring health check reports it); malformed XML is a deployment
/// error and fails at startup. The ring's content is never put in an exception message.
/// </summary>
public sealed class EnvironmentXmlRepository : IXmlRepository
{
    public const string ConfigurationKey = "DataProtection:KeyRing";

    private readonly IReadOnlyCollection<XElement> elements;

    public EnvironmentXmlRepository(string? keyRingXml) => elements = Parse(keyRingXml);

    public IReadOnlyCollection<XElement> GetAllElements() => elements
        .Select(element => new XElement(element))
        .ToList();

    public void StoreElement(XElement element, string friendlyName) =>
        throw new InvalidOperationException("The Data Protection key ring is read-only; keys are added by the rotation job.");

    private static IReadOnlyCollection<XElement> Parse(string? keyRingXml)
    {
        if (string.IsNullOrWhiteSpace(keyRingXml))
        {
            return [];
        }

        try
        {
            return XElement
                .Parse(keyRingXml)
                .Elements()
                .ToList();
        }
        catch (XmlException)
        {
            throw new InvalidOperationException($"{ConfigurationKey} is not well-formed XML.");
        }
    }
}
