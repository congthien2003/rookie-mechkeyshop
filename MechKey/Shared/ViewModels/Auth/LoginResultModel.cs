namespace Shared.ViewModels.Auth
{
    public class LoginResultModel
    {
        public ApplicationUserModel User { get; set; }
        public string AccessToken { get; set; }
    }
}
