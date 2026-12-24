using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using ApiProject.Entities;
using Microsoft.EntityFrameworkCore;

namespace ApiProject.Repositories
{
    public class ProductRepository : IProductRepository
    {
        private readonly NespressoContext _context;

        public ProductRepository(NespressoContext context)
        {
            _context = context;
        }

        public async Task<(IEnumerable<Product> products, int total)> GetAsync(string? name, string? desc, int?[] categoriesId, int? minPrice, int? maxPrice, int position, int skip)
        {
            var query = _context.Products.Include(product => product.Category).Where(product =>
            (name == null || (product.ProductName != null && product.ProductName.Contains(name)))
            && (desc == null || (product.Description != null && product.Description.Contains(desc)))
            && (categoriesId.Length == 0 || categoriesId.Contains(product.CategoryId))
            && (minPrice == null || product.Price >= minPrice)
            && (maxPrice == null || product.Price <= maxPrice))
            .OrderBy(product => product.Price);

            List<Product> products = await query
            .Include(p => p.Category)
            .Skip((position - 1) * skip)
            .Take(skip)
            .ToListAsync();

            int total = await query.CountAsync();
            return (products, total);
        }
        
        public async Task<Product?> GetByIdAsync(int id)
        {
            Product? product = await _context.Products.Include(product => product.Category).Where(p => p.Id == id).FirstOrDefaultAsync();
            return product;
        }
    }
}
