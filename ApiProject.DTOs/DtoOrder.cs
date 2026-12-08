using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ApiProject.DTOs
{
    public record DtoOrderForCreate(DateOnly? OrderDate, decimal Ordersum, int UserId, List<DtoOrderItem> OrderItems);
    public record DtoOrderPresentation(DateOnly OrderDate, decimal Ordersum, List<DtoOrderItemPresentation> OrderItems, UserDto User);
}
