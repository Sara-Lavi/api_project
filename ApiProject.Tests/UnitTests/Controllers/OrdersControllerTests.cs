using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using ApiProject.Controllers;
using ApiProject.DTOs;
using ApiProject.Entities;
using ApiProject.Services;
using AutoMapper;
using Microsoft.AspNetCore.Mvc;
using Moq;

namespace ApiProject.Tests.UnitTests.Controllers
{
    public class OrdersControllerTests
    {
        private readonly Mock<IOrderService> _orderServiceMock;
        private readonly Mock<IMapper> _mapperMock;
        private readonly OrdersController _ordersController;

        private readonly Order _order = new Order { Id = 5, UserId = 1, Ordersum = 60 };
        private readonly DtoOrderPresentation _orderPresentation = new DtoOrderPresentation(
            new DateOnly(2026, 12, 24), 60, new List<DtoOrderItemPresentation>(), new UserDto(1, "sara@example.com", "Sara", "Levi"));
        private readonly DtoOrderForCreate _orderForCreate = new DtoOrderForCreate(
            new DateOnly(2026, 12, 24), 60, 1, new List<DtoOrderItem> { new DtoOrderItem(1, 2) });

        public OrdersControllerTests()
        {
            _orderServiceMock = new Mock<IOrderService>();
            _mapperMock = new Mock<IMapper>();
            _ordersController = new OrdersController(_orderServiceMock.Object, _mapperMock.Object);

            _mapperMock.Setup(mapper => mapper.Map<DtoOrderPresentation>(_order)).Returns(_orderPresentation);
            _mapperMock.Setup(mapper => mapper.Map<Order>(_orderForCreate)).Returns(_order);
        }

        [Fact]
        public async Task Get_ExistingId_ReturnsOkWithOrderDto()
        {
            _orderServiceMock.Setup(service => service.GetByIdAsync(5)).ReturnsAsync(_order);

            ActionResult<DtoOrderPresentation> result = await _ordersController.Get(5);

            OkObjectResult okResult = Assert.IsType<OkObjectResult>(result.Result);
            Assert.Same(_orderPresentation, okResult.Value);
        }

        [Fact]
        public async Task Get_UnknownId_ReturnsNotFound()
        {
            _orderServiceMock.Setup(service => service.GetByIdAsync(It.IsAny<int>())).ReturnsAsync((Order?)null);

            ActionResult<DtoOrderPresentation> result = await _ordersController.Get(99);

            Assert.IsType<NotFoundResult>(result.Result);
        }

        [Fact]
        public async Task Post_ValidOrder_ReturnsCreatedAtGet()
        {
            _orderServiceMock.Setup(service => service.AddOrderAsync(_order)).ReturnsAsync(_order);

            ActionResult<DtoOrderPresentation> result = await _ordersController.Post(_orderForCreate);

            CreatedAtActionResult createdResult = Assert.IsType<CreatedAtActionResult>(result.Result);
            Assert.Equal(nameof(OrdersController.Get), createdResult.ActionName);
            Assert.Equal(_order.Id, createdResult.RouteValues?["id"]);
            Assert.Same(_orderPresentation, createdResult.Value);
        }

        [Fact]
        public async Task Post_ServiceRejectsOrder_ReturnsBadRequest()
        {
            _orderServiceMock.Setup(service => service.AddOrderAsync(It.IsAny<Order>())).ReturnsAsync((Order?)null);

            ActionResult<DtoOrderPresentation> result = await _ordersController.Post(_orderForCreate);

            Assert.IsType<BadRequestObjectResult>(result.Result);
        }
    }
}
