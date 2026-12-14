using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi.Models;

namespace ApiEcommerce.Api.OpenApiTransformers;

/// <summary>
/// Marks actions with [Obsolete] as deprecated in the OpenAPI document (Swagger UI shows them struck through).
/// The built-in OpenAPI generator ignores [Obsolete]; Swashbuckle reads it on its own.
/// </summary>
public sealed class ObsoleteOperationTransformer : IOpenApiOperationTransformer
{
	public Task TransformAsync(OpenApiOperation operation, OpenApiOperationTransformerContext context, CancellationToken cancellationToken)
	{
		var obsolete = context.Description.ActionDescriptor.EndpointMetadata
			.OfType<ObsoleteAttribute>()
			.FirstOrDefault();

		if (obsolete is not null)
		{
			operation.Deprecated = true;
			operation.Description = obsolete.Message; // shows your message in Swagger UI
		}

		return Task.CompletedTask;
	}
}
