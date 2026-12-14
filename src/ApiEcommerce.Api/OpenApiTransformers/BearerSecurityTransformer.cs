using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi.Models;

namespace ApiEcommerce.Api.OpenApiTransformers;

/// <summary>
/// Adds the "Bearer" JWT scheme to an OpenAPI document so Swagger UI shows the Authorize button.
/// Registered on every versioned document (v1, v2) in Program.cs.
/// </summary>
public sealed class BearerSecurityTransformer : IOpenApiDocumentTransformer
{
	public Task TransformAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken cancellationToken)
	{
		// 1) Define the security scheme: "this API accepts a JWT in the Authorization header"
		document.Components ??= new OpenApiComponents();
		document.Components.SecuritySchemes["Bearer"] = new OpenApiSecurityScheme
		{
			Type = SecuritySchemeType.Http, // the standard HTTP Authorization header
			Scheme = "bearer",              // Swagger UI adds "Bearer " before the token for you
			BearerFormat = "JWT",
			Description = "Paste the token you get from POST /api/v1/users/Login"
		};

		// 2) Apply that scheme to every operation (this is what makes Swagger UI send the header)
		document.SecurityRequirements.Add(new OpenApiSecurityRequirement
		{
			[new OpenApiSecurityScheme
			{
				Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
			}] = Array.Empty<string>()
		});

		return Task.CompletedTask;
	}
}
