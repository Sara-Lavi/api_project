using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using ApiProject.Entities;

namespace ApiProject.Repositories
{
    public interface IProductRepository
    {
        public Task<(IEnumerable<Product> products, int total)> GetAsync(string? name, string? desc, int?[] categoriesId, int? minPrice, int? maxPrice, int position, int skip);

        public Task<Product?> GetByIdAsync(int id);
    }
}
