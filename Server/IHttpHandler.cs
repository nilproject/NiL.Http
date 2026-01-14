using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace NiL.Http.Server
{
    public interface IHttpHandler
    {
        Regex Regex { get; }

        Task<bool> Handle(Match match, RequestContext requestContext);
    }
}
