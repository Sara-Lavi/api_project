using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace ApiProject.Entities;

public partial class User
{
    public int Id { get; set; }

    [Required]
    [EmailAddress]
    public string? Email { get; set; }

    [Required]
    public string? FirstName { get; set; }

    [Required]
    public string? LastName { get; set; }

    [Required]
    public string? Password { get; set; }

    public virtual ICollection<Order> Orders { get; set; } = new List<Order>();
}
