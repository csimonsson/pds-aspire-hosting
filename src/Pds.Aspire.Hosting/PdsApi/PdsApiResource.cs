using Aspire.Hosting.ApplicationModel;

namespace Pds.Aspire.Hosting.PdsApi;

public sealed class PdsApiResource(string name) : ContainerResource(name), IResourceWithConnectionString
{
    internal const string HttpEndpointName = "http";

    public Dictionary<string, string> Customers { get; } = [];

    private EndpointReference? _httpReference;

    public EndpointReference HttpEndpoint =>
        _httpReference ??= new(this, HttpEndpointName);

    public ReferenceExpression ConnectionStringExpression =>
        ReferenceExpression.Create(
            $"http://{HttpEndpoint.Property(EndpointProperty.HostAndPort)}"
        );
    
    internal void AddCustomer(string identifier, string name)
    {
        Customers.TryAdd(identifier, name);
    }
}

public class PdsApiCustomerResource(string name, PdsApiResource pdsApiParentResource)
    : Resource(name), IResourceWithParent<PdsApiResource>
{
    public PdsApiResource Parent { get; } = pdsApiParentResource ?? throw new ArgumentNullException(nameof(pdsApiParentResource));
}
