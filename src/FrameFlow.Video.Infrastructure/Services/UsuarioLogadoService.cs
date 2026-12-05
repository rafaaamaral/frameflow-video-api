using FrameFlow.Video.Application.Common.Interfaces;
using Microsoft.AspNetCore.Http;
using System.Diagnostics.CodeAnalysis;

namespace FrameFlow.Video.Infrastructure.Services
{
    [ExcludeFromCodeCoverage]
    public class UsuarioLogadoService : IUsuarioLogadoService
    {
        private const string ClaimSub = "sub";

        private readonly IHttpContextAccessor _httpContextAccessor;

        public UsuarioLogadoService(IHttpContextAccessor httpContextAccessor)
        {
            _httpContextAccessor = httpContextAccessor;
        }

        public Guid? UniqueCode =>
            Guid.TryParse(_httpContextAccessor.HttpContext?.User.FindFirst(ClaimSub)?.Value, out var uniqueCode)
            && uniqueCode != Guid.Empty
                ? uniqueCode
                : null;
    }
}
