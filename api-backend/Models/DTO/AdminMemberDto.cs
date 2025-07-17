using System;

namespace api_backend.Models.DTO
{
    public class AdminMemberDto
    {
        public int UserId { get; set; }
        public string Name { get; set; }
        public string Email { get; set; }
        public string Phone { get; set; }
        public int? Gender { get; set; }
        public DateTime? Birthdate { get; set; }
        public int Status { get; set; }
        public DateTime Registerdate { get; set; }
        public DateTime? LastLogin { get; set; }
        public bool IsThirdparty { get; set; }
        public string PicPath { get; set; }
    }

    public class CreateMemberDto
    {
        public string Name { get; set; }
        public string Email { get; set; }
        public string Phone { get; set; }
        public int? Gender { get; set; }
        public DateTime? Birthdate { get; set; }
        public string Password { get; set; }
        public string PicPath { get; set; }
    }

    public class UpdateMemberDto
    {
        public string Name { get; set; }
        public string Email { get; set; }
        public string Phone { get; set; }
        public int? Gender { get; set; }
        public DateTime? Birthdate { get; set; }
        public string Password { get; set; }
        public int Status { get; set; }
        public string PicPath { get; set; }
    }

    public class UpdateStatusDto
    {
        public int Status { get; set; }
    }
} 