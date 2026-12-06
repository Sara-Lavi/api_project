using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using ApiProject.Entities;
using Microsoft.EntityFrameworkCore;

namespace ApiProject.Repositories
{
    public class CategoryRepository : ICategoryRepository
    {
        private readonly NesspresoContext _context;

        public CategoryRepository(NesspresoContext context)
        {
            _context = context;
        }

        public async Task<IEnumerable<Category>> GetAsync()
        {
            return await _context.Categories.ToListAsync();
        }
    }
}
