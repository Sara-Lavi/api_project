using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using ApiProject.Entities;

namespace ApiProject.Services
{

    public interface ICategoryServicecs
    {
        public Task<IEnumerable<Category>> GetAsync();
    }
}
