using ApiProject.DTOs;
using ApiProject.Entities;
using AutoMapper;

namespace ApiProject
{
    public class AutoMapper : Profile
    {
        public AutoMapper()
        {
            CreateMap<User, UserDto>();
            CreateMap<UserRequestDto, User>();
            CreateMap<CategoryDto, Category>();
            CreateMap<Product, ProductDto>();
            CreateMap<DtoOrderForCreate, Order>();
            CreateMap<Order, DtoOrderPresentation>();
            CreateMap<DtoOrderItem, OrderItem>();
            CreateMap<DtoOrderItemPresentation, OrderItem>();
        }
    }
}
