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
    public class ProductsControllerTests
    {
        private readonly Mock<IProductService> _productServiceMock;
        private readonly Mock<IMapper> _mapperMock;
        private readonly ProductsController _productsController;

        public ProductsControllerTests()
        {
            _productServiceMock = new Mock<IProductService>();
            _mapperMock = new Mock<IMapper>();
            _productsController = new ProductsController(_productServiceMock.Object, _mapperMock.Object);
        }

        [Fact]
        public async Task Get_ProductsFound_ReturnsOkWithProductDtos()
        {
            List<Product> products = new List<Product> { new Product { Id = 1 } };
            List<ProductDto> productDtos = new List<ProductDto> { new ProductDto(1, "Espresso Capsules", 30, "Strong coffee", "espresso.png", "Coffee") };
            int?[] categoriesId = new int?[0];
            _productServiceMock.Setup(service => service.GetAsync(null, null, categoriesId, null, null, 1, 10)).ReturnsAsync((products, 1));
            _mapperMock.Setup(mapper => mapper.Map<IEnumerable<ProductDto>>(products)).Returns(productDtos);

            ActionResult<IEnumerable<ProductDto>> result = await _productsController.Get(null, null, categoriesId, null, null, 1, 10);

            OkObjectResult okResult = Assert.IsType<OkObjectResult>(result.Result);
            Assert.Same(productDtos, okResult.Value);
        }

        [Fact]
        public async Task Get_ServiceReturnsNullProducts_ReturnsNotFound()
        {
            _productServiceMock
                .Setup(service => service.GetAsync(It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<int?[]>(), It.IsAny<int?>(), It.IsAny<int?>(), It.IsAny<int>(), It.IsAny<int>()))
                .ReturnsAsync((null!, 0));

            ActionResult<IEnumerable<ProductDto>> result = await _productsController.Get("Tea", null, new int?[0], null, null, 1, 10);

            Assert.IsType<NotFoundResult>(result.Result);
        }

        [Fact]
        public async Task GetById_ExistingId_ReturnsOkWithProductDto()
        {
            Product product = new Product { Id = 3 };
            ProductDto productDto = new ProductDto(3, "Vertuo Machine", 600, "Coffee machine", "vertuo.png", "Machines");
            _productServiceMock.Setup(service => service.GetByIdAsync(3)).ReturnsAsync(product);
            _mapperMock.Setup(mapper => mapper.Map<ProductDto>(product)).Returns(productDto);

            ActionResult<ProductDto?> result = await _productsController.Get(3);

            OkObjectResult okResult = Assert.IsType<OkObjectResult>(result.Result);
            Assert.Same(productDto, okResult.Value);
        }

        [Fact]
        public async Task GetById_UnknownId_ReturnsNotFound()
        {
            _productServiceMock.Setup(service => service.GetByIdAsync(It.IsAny<int>())).ReturnsAsync((Product?)null);

            ActionResult<ProductDto?> result = await _productsController.Get(99);

            Assert.IsType<NotFoundResult>(result.Result);
        }
    }
}
