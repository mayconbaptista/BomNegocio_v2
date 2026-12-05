using Microsoft.AspNetCore.Identity;

namespace Auth.WebApi.Models
{
    public class UserModel : IdentityUser
    {
        public const int FullNameMaxLength = 150;

        /// <summary>
        /// Nome de exibição da pessoa (atributo de perfil). Aceita espaço e acento e pode se repetir.
        /// Não confundir com <see cref="IdentityUser.UserName"/>, que é o identificador único de login
        /// e recebe o e-mail (ver <c>AuthService.RegisterAsync</c>).
        /// </summary>
        public required string FullName { get; set; }
    }
}
