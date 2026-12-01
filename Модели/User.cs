using System;
using System.Collections.Generic;
using System.Text;

namespace EduPlatform
{
    public class User
    {
        public enum UserRole
        {
            Student,
            Teacher,
            Admin
        }
        public int id { get; set; }
        public string login { get; set; }
        public string pass { get; set; }
        public string email { get; set; }
        public string phone { get; set; }
        public string reg_data { get; set; }
        public string firstname { get; set; }
        public string surname { get; set; }
        public string patronymic { get; set; }
        public string shortName => $"{surname} {firstname[0]}. {patronymic?[0]}.";
        public string fullName => $"{surname} {firstname} {patronymic}".Trim();
        public string role { get; set; }
        public User()
        {
        }
        public User(string login, string pass)
        {
            this.login = login;
            this.pass = pass;
        }
    }
}
