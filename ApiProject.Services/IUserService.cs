using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using ApiProject.Entities;

namespace ApiProject.Services
{
    public interface IUserService
    {
        public Task<User> NewUserAsync(User user);

        public Task<User?> LoginAsync(LoginUser userlogin);

        public Task UpdateAsync(int id, User users);

        public Task<User?> GetByIdAsync(int id);
    }
}
