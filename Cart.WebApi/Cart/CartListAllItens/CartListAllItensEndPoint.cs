
using Cart.WebApi.Dtos;

namespace Cart.WebApi.Cart.CartListAllItens;

public class CartListAllItensEndPoint : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapGet("/Cart/itens", async (ISender sender, HttpContext httpContext) =>
        {
            var nameIdentifier = httpContext.Items["NameIdentifier"] as string;

            var query = new CartListAllItensQuery(Guid.Parse(nameIdentifier!));

            var result = await sender.Send(query);

            // Contrato público: só productId e quantity (sem Id/CartId internos).
            return Results.Ok(result.Adapt<List<CartItemDto>>());

        }).WithName("ListAllItens")
        .Produces<List<CartItemDto>>(StatusCodes.Status200OK)
        .RequireAuthorization()
        .AddEndpointFilter<ExtractIdentifierFromTokenEndPointFilter>()
        .WithSummary("List All Itens")
        .WithDescription("List All Itens");
    }
}
