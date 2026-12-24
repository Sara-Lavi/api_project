using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using ApiProject.Entities;
using ApiProject.Repositories;

namespace ApiProject.Services
{
    public class ProductService : IProductService
    {
        private readonly IProductRepository _productRepository;

        public ProductService(IProductRepository productRepository)
        {
            _productRepository = productRepository;
        }
        public async Task<(IEnumerable<Product> products, int total)> GetAsync(string? name, string? desc, int?[] categoriesId, int? minPrice, int? maxPrice, int position, int skip)
        {
            return await _productRepository.GetAsync(name, desc, categoriesId, minPrice, maxPrice, position, skip);
        }

        public async Task<Product?> GetByIdAsync(int id)
        {
            return await _productRepository.GetByIdAsync(id);
    }
    }
}
