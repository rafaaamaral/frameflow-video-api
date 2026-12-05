using System.Diagnostics.CodeAnalysis;

namespace FrameFlow.Video.Domain.Common.Entities
{
    [ExcludeFromCodeCoverage]
    public class BaseDomain
    {
        public int Id { get; set; }
        public Guid UniqueCode { get; set; } = Guid.NewGuid();
    }
}
