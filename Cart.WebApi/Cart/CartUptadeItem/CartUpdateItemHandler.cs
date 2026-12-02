
using BuildBlocks.Domain.Exceptions;
using Cart.WebApi.Dtos;

namespace Cart.WebApi.Cart.CartUptadeItem;

/// <param name="Quantity">Delta a aplicar (+1 / -1), não a quantidade final.</param>
public record CartUpdateItemCommand(Guid CartId, Guid ProductId, int Quantity) : ICommand<CartItemDto>;

public class CartUpdateItemHandler(IUnitOfWork unitOfWork) : ICommandHandler<CartUpdateItemCommand, CartItemDto>
{
    public async Task<CartItemDto> Handle(CartUpdateItemCommand request, CancellationToken cancellationToken)
    {
        var item = await unitOfWork.CartRepository.GetItemAsync(request.CartId, request.ProductId)
            ?? throw new BadRequestException("Produto não encontrado no carrinho");

        // uint + int já vira long em C#; explícito para deixar claro que pode ficar negativo.
        long newQuantity = item.Quantity + request.Quantity;

        if (newQuantity <= 0)
        {
            unitOfWork.CartRepository.RemoveItem(item);
            newQuantity = 0;
        }
        else
        {
            item.Quantity = (uint)newQuantity;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        // Devolve o estado RESULTANTE. Antes, ao remover, a resposta trazia a
        // quantidade antiga e o front mantinha o item na tela.
        return new CartItemDto { ProductId = item.ProductId, Quantity = (uint)newQuantity };
    }
}
