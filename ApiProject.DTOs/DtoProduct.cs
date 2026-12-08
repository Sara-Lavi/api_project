using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ApiProject.DTOs
{
    public record ProductDto(int Id, string ProductName, int Price, string Description, string ImageUrl, string CategoryCategoryName);
}
