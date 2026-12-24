using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using ApiProject.Entities;
using ApiProject.Repositories;
using ApiProject.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace ApiProject.Tests.UnitTests.Services
{
    public class OrderServiceTests
    {
        private readonly Mock<IOrderRepository> _orderRepositoryMock;
        private readonly Mock<IProductRepository> _productRepositoryMock;
        private readonly OrderService _orderService;

        public OrderServiceTests()
        {
            _orderRepositoryMock = new Mock<IOrderRepository>();
            _productRepositoryMock = new Mock<IProductRepository>();
            _orderService = new OrderService(_orderRepositoryMock.Object, _productRepositoryMock.Object, NullLogger<OrderService>.Instance);

            _productRepositoryMock.Setup(repository => repository.GetByIdAsync(1)).ReturnsAsync(new Product { Id = 1, Price = 30 });
            _productRepositoryMock.Setup(repository => repository.GetByIdAsync(2)).ReturnsAsync(new Product { Id = 2, Price = 25 });
            _orderRepositoryMock.Setup(repository => repository.AddOrderAsync(It.IsAny<Order>())).ReturnsAsync((Order order) => order);
        }

        // 2 x 30 + 4 x 25 = 160
        private static Order CreateOrder(decimal clientSum)
        {
            return new Order
            {
                UserId = 1,
                Ordersum = clientSum,
                OrderItems = new List<OrderItem>
                {
                    new OrderItem { ProductId = 1, Quantity = 2 },
                    new OrderItem { ProductId = 2, Quantity = 4 }
                }
            };
        }

        [Fact]
        public async Task AddOrderAsync_CorrectSum_SavesOrderWithSameSum()
        {
            Order order = CreateOrder(clientSum: 160);

            Order? createdOrder = await _orderService.AddOrderAsync(order);

            Assert.NotNull(createdOrder);
            Assert.Equal(160, createdOrder.Ordersum);
            _orderRepositoryMock.Verify(repository => repository.AddOrderAsync(order), Times.Once);
        }

        [Fact]
        public async Task AddOrderAsync_WrongSumFromClient_SavesOrderWithSumFromProductPrices()
        {
            Order order = CreateOrder(clientSum: 1);

            Order? createdOrder = await _orderService.AddOrderAsync(order);

            Assert.NotNull(createdOrder);
            Assert.Equal(160, createdOrder.Ordersum);
        }

        [Fact]
        public async Task AddOrderAsync_ProductDoesNotExist_ReturnsNullAndDoesNotSave()
        {
            _productRepositoryMock.Setup(repository => repository.GetByIdAsync(99)).ReturnsAsync((Product?)null);
            Order order = new Order { UserId = 1, Ordersum = 10, OrderItems = new List<OrderItem> { new OrderItem { ProductId = 99, Quantity = 1 } } };

            Order? createdOrder = await _orderService.AddOrderAsync(order);

            Assert.Null(createdOrder);
            _orderRepositoryMock.Verify(repository => repository.AddOrderAsync(It.IsAny<Order>()), Times.Never);
        }

        [Fact]
        public async Task AddOrderAsync_ItemWithoutProductId_ReturnsNullAndDoesNotSave()
        {
            Order order = new Order { UserId = 1, Ordersum = 10, OrderItems = new List<OrderItem> { new OrderItem { ProductId = null, Quantity = 1 } } };

            Order? createdOrder = await _orderService.AddOrderAsync(order);

            Assert.Null(createdOrder);
            _orderRepositoryMock.Verify(repository => repository.AddOrderAsync(It.IsAny<Order>()), Times.Never);
        }

        [Fact]
        public async Task GetByIdAsync_ExistingId_ReturnsOrder()
        {
            Order existingOrder = new Order { Id = 5 };
            _orderRepositoryMock.Setup(repository => repository.GetByIdAsync(5)).ReturnsAsync(existingOrder);

            Order? order = await _orderService.GetByIdAsync(5);

            Assert.Same(existingOrder, order);
        }

        [Fact]
        public async Task GetByIdAsync_UnknownId_ReturnsNull()
        {
            _orderRepositoryMock.Setup(repository => repository.GetByIdAsync(It.IsAny<int>())).ReturnsAsync((Order?)null);

            Order? order = await _orderService.GetByIdAsync(99);

            Assert.Null(order);
        }
    }
}
