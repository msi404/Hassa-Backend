using Hassa_Backend.Models.Enums;
using Microsoft.AspNetCore.Identity;
using System.ComponentModel.DataAnnotations.Schema;

namespace Hassa_Backend.Models.Entities
{
    public class User : IdentityUser<Guid>
    {


        public string? ImgPath { get; set; }

        public string FullName { get; set; }



        public UserState State { get; set; } = UserState.InActive;
        public string? FcmToken { get; set; }

        public bool isOTPActivated { get; set; } = false;


    }


   
    

}
