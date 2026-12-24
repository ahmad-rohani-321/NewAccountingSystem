using System;
using System.ComponentModel.DataAnnotations;

namespace NewAccountingSystem.Server.Models.Settings;

public class Settings
{
    [Key]
    public string? Key { get; set; }
    public string? Value { get; set; }
}
