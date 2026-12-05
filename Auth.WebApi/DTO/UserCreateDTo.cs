using System.ComponentModel.DataAnnotations;

namespace Auth.WebApi.DTO
{
    public record UserCreateDTo
    {
        [Required(ErrorMessage = "É obrigatório.")]
        [StringLength(UserModel.FullNameMaxLength, MinimumLength = 3, ErrorMessage = "Deve ter entre {2} e {1} caracteres.")]
        public string FullName { get; set; }

        [Required(ErrorMessage = "É obrigatório.")]
        [EmailAddress(ErrorMessage = "Email inválido.")]
        public string Email { get; set; }

        [Required(ErrorMessage = "É obrigatório.")]
        [Phone(ErrorMessage = "Telefone inválido")]
        public string PhoneNumber { get; set; }

        [Required(ErrorMessage = "É obrigatório.")]
        [DataType(DataType.Password)]
        public string Password { get; set; }

        [Required(ErrorMessage = "É obrigatório.")]
        [Compare("Password", ErrorMessage = "As senhas não coincidem")]
        public string ConfirmPassword { get; set; }
    }
}
