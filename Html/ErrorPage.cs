using System.Text;

namespace NiL.Http.Html
{
    public sealed class ErrorPage
    {
        public StatusCode Code { get; private set; }
        public string Message { get; private set; }

        public ErrorPage(StatusCode code, string message)
        {
            Code = code;
            Message = message;
        }

        public ErrorPage(int code, string message)
        {
            Code = (StatusCode)code;
            Message = message;
        }

        public override string ToString()
        {
            var page = new HtmlPage()
            {
                new HtmlElement("div")
                {
                    Attributes = { { "id", "content" } },
                    Children =
                    {
                        new HtmlElement("div")
                        {
                            Attributes = { { "id", "title" } },
                            Children = { new Text(((int)Code).ToString()) }
                        },
                        new HtmlElement("div")
                        {
                            Attributes = { { "id", "bottomtext" } },
                            Children = { new Text(Message) }
                        },
                    }
                }
            };
            page.Head.Add(new HtmlElement("style")
            {
                Attributes =
                {
                    { "type", "text/css" }
                },
                Children =
                {
                    new Text(
@"
    html {
        height: 100%;
    }
    * {
        text-align: center;
        font-family: Verdana, sans-serif;
    }
    body {
        height: 100%;
    }
    #content {
        position: relative;
        top: 25%;
    }
    #title {
        font-size: 80px
    }
")
                }
            });
            page.Body.Add(new HtmlElement("meta") { Attributes = { { "charset", Encoding.UTF8.BodyName } } });
            return page.ToString();
        }
    }
}
