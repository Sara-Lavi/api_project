using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using ApiProject.Entities;
using ApiProject.Repositories;
using Microsoft.EntityFrameworkCore;

namespace ApiProject.Tests.IntegrationTests
{
    [Collection(DatabaseCollection.Name)]
    public class OrderRepositoryIntegrationTests
    {
        private readonly DatabaseFixture _fixture;

        public OrderRepositoryIntegrationTests(DatabaseFixture fixture)
        {
            _fixture = fixture;
        }

        private async Task<(User user, Product product)> SeedUserAndProductAsync()
        {
            using NespressoContext context = _fixture.CreateContext();
            User user = new User { Email = $"{Guid.NewGuid():N}@example.com", FirstName = "Sara", LastName = "Levi", Password = "Str0ng!Pass" };
            Product product = new Product { ProductName = "Espresso", Price = 30 };
            context.Users.Add(user);
            context.Products.Add(product);
            await context.SaveChangesAsync();
            return (user, product);
        }

        [Fact]
        public async Task AddOrderAsync_ValidOrder_SavesOrderWithItems()
        {
            var (user, product) = await SeedUserAndProductAsync();
            using NespressoContext context = _fixture.CreateContext();
            OrderRepository orderRepository = new OrderRepository(context);
            Order newOrder = new Order
            {
                UserId = user.Id,
                OrderDate = new DateOnly(2026, 12, 24),
                Ordersum = 60,
                OrderItems = new List<OrderItem> { new OrderItem { ProductId = product.Id, Quantity = 2 } }
            };

            Order createdOrder = await orderRepository.AddOrderAsync(newOrder);

            using NespressoContext verifyContext = _fixture.CreateContext();
            Order? savedOrder = await verifyContext.Orders.Include(order => order.OrderItems).FirstOrDefaultAsync(order => order.Id == createdOrder.Id);
            Assert.NotNull(savedOrder);
            Assert.Equal(60, savedOrder.Ordersum);
            OrderItem savedItem = Assert.Single(savedOrder.OrderItems);
            Assert.Equal(product.Id, savedItem.ProductId);
            Assert.Equal(2, savedItem.Quantity);
        }

        [Fact]
        public async Task AddOrderAsync_UserDoesNotExist_ThrowsDbUpdateException()
        {
            using NespressoContext context = _fixture.CreateContext();
            OrderRepository orderRepository = new OrderRepository(context);
            Order orderOfMissingUser = new Order { UserId = 999999, Ordersum = 10 };

            await Assert.ThrowsAsync<DbUpdateException>(() => orderRepository.AddOrderAsync(orderOfMissingUser));
        }

        [Fact]
        public async Task AddOrderAsync_ProductDoesNotExist_ThrowsDbUpdateException()
        {
            var (user, _) = await SeedUserAndProductAsync();
            using NespressoContext context = _fixture.CreateContext();
            OrderRepository orderRepository = new OrderRepository(context);
            Order orderOfMissingProduct = new Order
            {
                UserId = user.Id,
                Ordersum = 10,
                OrderItems = new List<OrderItem> { new OrderItem { ProductId = 999999, Quantity = 1 } }
            };

            await Assert.ThrowsAsync<DbUpdateException>(() => orderRepository.AddOrderAsync(orderOfMissingProduct));
        }

        [Fact]
        public async Task GetByIdAsync_ExistingId_ReturnsOrder()
        {
            var (user, _) = await SeedUserAndProductAsync();
            Order seededOrder = new Order { UserId = user.Id, Ordersum = 30 };
            using (NespressoContext seedContext = _fixture.CreateContext())
            {
                seedContext.Orders.Add(seededOrder);
                await seedContext.SaveChangesAsync();
            }
            using NespressoContext context = _fixture.CreateContext();
            OrderRepository orderRepository = new OrderRepository(context);

            Order? order = await orderRepository.GetByIdAsync(seededOrder.Id);

            Assert.NotNull(order);
            Assert.Equal(user.Id, order.UserId);
        }

        [Fact]
        public async Task GetByIdAsync_UnknownId_ReturnsNull()
        {
            using NespressoContext context = _fixture.CreateContext();
            OrderRepository orderRepository = new OrderRepository(context);

            Order? order = await orderRepository.GetByIdAsync(999999);

            Assert.Null(order);
        }
    }
}
