using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using ApiProject.DTOs;
using ApiProject.Entities;
using AutoMapper;

namespace ApiProject.Tests.UnitTests.Mapping
{
    // Controller tests mock IMapper, so these tests are the only ones that exercise the real profile in AutoMapper.cs.
    public class AutoMapperProfileTests
    {
        private readonly IMapper _mapper;

        public AutoMapperProfileTests()
        {
            MapperConfiguration configuration = new MapperConfiguration(config => config.AddProfile<ApiProject.AutoMapper>());
            _mapper = configuration.CreateMapper();
        }

        [Fact]
        public void Map_UserToUserDto_CopiesFieldsWithoutPassword()
        {
            User user = new User { Id = 1, Email = "sara@example.com", FirstName = "Sara", LastName = "Levi", Password = "Str0ng!Pass" };

            UserDto userDto = _mapper.Map<UserDto>(user);

            Assert.Equal(new UserDto(1, "sara@example.com", "Sara", "Levi"), userDto);
        }

        [Fact]
        public void Map_UserRequestDtoToUser_CopiesAllFields()
        {
            UserRequestDto userRequestDto = new UserRequestDto("sara@example.com", "Sara", "Levi", "Str0ng!Pass");

            User user = _mapper.Map<User>(userRequestDto);

            Assert.Equal("sara@example.com", user.Email);
            Assert.Equal("Sara", user.FirstName);
            Assert.Equal("Levi", user.LastName);
            Assert.Equal("Str0ng!Pass", user.Password);
        }

        [Fact]
        public void Map_CategoriesToCategoryDtos_MapsEveryCategory()
        {
            List<Category> categories = new List<Category>
            {
                new Category { Id = 1, CategoryName = "Coffee" },
                new Category { Id = 2, CategoryName = "Machines" }
            };

            IEnumerable<CategoryDto> categoryDtos = _mapper.Map<IEnumerable<CategoryDto>>(categories);

            Assert.Equal(new[] { new CategoryDto(1, "Coffee"), new CategoryDto(2, "Machines") }, categoryDtos);
        }

        [Fact]
        public void Map_ProductToProductDto_FlattensCategoryName()
        {
            Product product = new Product
            {
                Id = 3, ProductName = "Vertuo Machine", Price = 600, Description = "Coffee machine", ImageUrl = "vertuo.png",
                Category = new Category { Id = 2, CategoryName = "Machines" }
            };

            ProductDto productDto = _mapper.Map<ProductDto>(product);

            Assert.Equal(new ProductDto(3, "Vertuo Machine", 600, "Coffee machine", "vertuo.png", "Machines"), productDto);
        }

        [Fact]
        public void Map_ProductWithoutCategory_CategoryNameIsNull()
        {
            Product product = new Product { Id = 3, ProductName = "Vertuo Machine", Price = 600, Category = null };

            ProductDto productDto = _mapper.Map<ProductDto>(product);

            Assert.Null(productDto.CategoryCategoryName);
        }

        [Fact]
        public void Map_DtoOrderForCreateToOrder_MapsOrderAndItems()
        {
            DtoOrderForCreate orderForCreate = new DtoOrderForCreate(
                new DateOnly(2026, 12, 24), 160, 1,
                new List<DtoOrderItem> { new DtoOrderItem(1, 2), new DtoOrderItem(2, 4) });

            Order order = _mapper.Map<Order>(orderForCreate);

            Assert.Equal(new DateOnly(2026, 12, 24), order.OrderDate);
            Assert.Equal(160, order.Ordersum);
            Assert.Equal(1, order.UserId);
            Assert.Equal(new int?[] { 1, 2 }, order.OrderItems.Select(item => item.ProductId));
            Assert.Equal(new int?[] { 2, 4 }, order.OrderItems.Select(item => item.Quantity));
        }

        [Fact]
        public void Map_OrderToDtoOrderPresentation_MapsUserItemsAndProducts()
        {
            Order order = new Order
            {
                Id = 5, OrderDate = new DateOnly(2026, 12, 24), Ordersum = 60,
                User = new User { Id = 1, Email = "sara@example.com", FirstName = "Sara", LastName = "Levi" },
                OrderItems = new List<OrderItem>
                {
                    new OrderItem
                    {
                        Id = 7, Quantity = 2,
                        Product = new Product { Id = 1, ProductName = "Espresso Capsules", Price = 30, Category = new Category { CategoryName = "Coffee" } }
                    }
                }
            };

            DtoOrderPresentation orderPresentation = _mapper.Map<DtoOrderPresentation>(order);

            Assert.Equal(60, orderPresentation.Ordersum);
            Assert.Equal(new UserDto(1, "sara@example.com", "Sara", "Levi"), orderPresentation.User);
            DtoOrderItemPresentation item = Assert.Single(orderPresentation.OrderItems);
            Assert.Equal(7, item.Id);
            Assert.Equal(2, item.Quantity);
            Assert.Equal("Espresso Capsules", item.Product.ProductName);
            Assert.Equal("Coffee", item.Product.CategoryCategoryName);
        }
    }
}
