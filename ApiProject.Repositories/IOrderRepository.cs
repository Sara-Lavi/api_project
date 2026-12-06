using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using ApiProject.Entities;

namespace ApiProject.Repositories
{
    public interface IOrderRepository
    {
        public Task<Order> AddOrderAsync(Order order);
        public Task<Order?> GetByIdAsync(int id);
    }
}
