using System.Text.Json;
using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Pds.Api.Client;
using Pds.Api.Client.Endpoints;

namespace Pds.Aspire.Hosting.PdsApi;

public static class PdsApiResourceBuilderExtensions
{
    public static IResourceBuilder<PdsApiResource> AddPdsApi(
        this IDistributedApplicationBuilder builder,
        string name)
    {
        var pdsApiResource = new PdsApiResource(name);

        builder.Eventing.Subscribe<ResourceReadyEvent>(pdsApiResource, async (@event, ct) =>
        {
            if (pdsApiResource.Customers.Count == 0)
            {
                return;
            }

            var host = await pdsApiResource.ConnectionStringExpression.GetValueAsync(ct);

            var factory = new PdsClientFactory(new PDSClientOptions
            {
                Host = host ?? throw new ArgumentException("Missing host"),
            }, new HttpClient());
            
            var client = factory.GetClient();
            var existingCustomers = await client.Customers.List(ct: ct);
            
            foreach (var customerDict in pdsApiResource.Customers)
            {
                var customer = existingCustomers.FirstOrDefault(c => c.Identifier == customerDict.Key) ??
                               await client.Customers.Create(customerDict.Value, customerDict.Key, ct);

                if (builder.Resources.FirstOrDefault(n => string.Equals(n.Name, customerDict.Key, StringComparison.OrdinalIgnoreCase))
                    is PdsApiCustomerResource res)
                {
                    foreach (var routine in res.Annotations.OfType<PdsApiCustomerRoutineAnnotation>())
                    {
                        if (customer.Routines.All(n => n.Identifier != routine.Identifier))
                        {
                            await client.Customers.Routines.Create(customer.CustomerKey, routine.Name, routine.Identifier, ct);   
                        }
                    }
                    
                    foreach (var attribute in res.Annotations.OfType<PdsApiCustomerAttributeAnnotation>())
                    {
                        if (File.Exists(attribute.Value))
                        {
                            var content = await File.ReadAllTextAsync(attribute.Value, ct);
                            await client.Customers.SetAttribute(
                                customer.CustomerKey, 
                                attribute.Name, 
                                JsonDocument.Parse(content),
                                ct
                            );
                        }
                        else
                        {
                            await client.Customers.SetAttribute(customer.CustomerKey, attribute.Name, attribute.Value, ct);
                        }
                    }
                }
            }
        });

        return builder.AddResource(pdsApiResource)
            .WithImage(PdsApiContainerImageTags.Image)
            .WithImageRegistry(PdsApiContainerImageTags.Registry)
            .WithImageTag(PdsApiContainerImageTags.Tag)
            .WithHttpEndpoint(
                targetPort: 8080,
                isProxied: false,
                name: PdsApiResource.HttpEndpointName);
    }

    public static IResourceBuilder<PdsApiCustomerResource> WithCustomer(
        this IResourceBuilder<PdsApiResource> builder, [ResourceName] string identifier, string name)
    {
        var customerResource = new PdsApiCustomerResource(name, builder.Resource);
        builder.Resource.AddCustomer(identifier, name);

        return builder.ApplicationBuilder
            .AddResource(customerResource);
    }
    
    public static IResourceBuilder<PdsApiCustomerResource> WithRoutine(
        this IResourceBuilder<PdsApiCustomerResource> builder, string identifier, string name)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(identifier);
        ArgumentNullException.ThrowIfNull(name);
        
        builder.WithAnnotation(new PdsApiCustomerRoutineAnnotation(identifier, name));
        
        return builder;
    }
    
    public static IResourceBuilder<PdsApiCustomerResource> WithAttribute(
        this IResourceBuilder<PdsApiCustomerResource> builder, string name, string value)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(value);
        
        builder.WithAnnotation(new PdsApiCustomerAttributeAnnotation(name, value));
        
        return builder;
    }
}

internal sealed class PdsApiCustomerRoutineAnnotation : IResourceAnnotation
{
    public PdsApiCustomerRoutineAnnotation(string identifier, string name)
    {
        ArgumentNullException.ThrowIfNull(identifier);
        Identifier = identifier;
        
        ArgumentNullException.ThrowIfNull(name);
        Name = name;
    }

    public string Identifier { get; }
    public string Name { get; }
}

internal sealed class PdsApiCustomerAttributeAnnotation : IResourceAnnotation
{
    public PdsApiCustomerAttributeAnnotation(string name, string value)
    {
        ArgumentNullException.ThrowIfNull(name);
        Name = name;
        
        ArgumentNullException.ThrowIfNull(name);
        Value = value;
    }

    public string Name { get; }
    public string Value { get; }
}

internal static class PdsApiContainerImageTags
{
    internal const string Registry = "ghcr.io";
    internal const string Image = "parajett/pds-api";
    internal const string Tag = "1.0.0-beta.1.2";
}
