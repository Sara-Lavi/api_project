using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using ApiProject.Entities;
using ApiProject.Repositories;
using Microsoft.EntityFrameworkCore;
using Moq;

namespace ApiProject.Tests.UnitTests.Repositories
{
    public class OrderRepositoryUnitTests
    {
        private readonly Mock<NespressoContext> _contextMock;
        private readonly Mock<DbSet<Order>> _ordersMock;
        private readonly OrderRepository _orderRepository;

        public OrderRepositoryUnitTests()
        {
            _contextMock = new Mock<NespressoContext>(new DbContextOptions<NespressoContext>());
            _ordersMock = new Mock<DbSet<Order>>();
            _contextMock.Setup(context => context.Orders).Returns(_ordersMock.Object);
            _orderRepository = new OrderRepository(_contextMock.Object);
        }

        [Fact]
        public async Task AddOrderAsync_ValidOrder_AddsOrderAndSavesChanges()
        {
            Order newOrder = new Order { UserId = 1, Ordersum = 60 };

            Order createdOrder = await _orderRepository.AddOrderAsync(newOrder);

            Assert.Same(newOrder, createdOrder);
            _ordersMock.Verify(orders => orders.AddAsync(newOrder, It.IsAny<CancellationToken>()), Times.Once);
            _contextMock.Verify(context => context.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task GetByIdAsync_ExistingId_ReturnsOrder()
        {
            Order existingOrder = new Order { Id = 5, UserId = 1, Ordersum = 60 };
            _ordersMock.Setup(orders => orders.FindAsync(5)).ReturnsAsync(existingOrder);

            Order? order = await _orderRepository.GetByIdAsync(5);

            Assert.Same(existingOrder, order);
        }

        [Fact]
        public async Task GetByIdAsync_UnknownId_ReturnsNull()
        {
            _ordersMock.Setup(orders => orders.FindAsync(It.IsAny<object[]>())).ReturnsAsync((Order?)null);

            Order? order = await _orderRepository.GetByIdAsync(99);

            Assert.Null(order);
        }
    }
}
