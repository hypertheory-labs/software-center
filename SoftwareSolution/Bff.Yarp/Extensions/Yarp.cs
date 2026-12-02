using Bff.Yarp.Extensions.Transforms;
using Yarp.ReverseProxy.Transforms;

namespace Bff.Yarp.Extensions;



public static class YarpExtensions
{
    extension(IHostApplicationBuilder builder)
    {
        public IHostApplicationBuilder AddBffYarpReverseProxy()
        {
  
            builder.Services.AddSingleton<AddBearerTokenToHeadersTransform>();



            builder.Services
                .AddReverseProxy()
                .LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"))
                .AddTransforms(builderContext =>
                {
                 
                    builderContext.RequestTransforms.Add(new RequestHeaderRemoveTransform("Cookie"));

                    if (!string.IsNullOrEmpty(builderContext.Route.AuthorizationPolicy) &&
                        builderContext.Route.AuthorizationPolicy != "Anonymous")
                        builderContext.RequestTransforms.Add(builderContext.Services
                            .GetRequiredService<AddBearerTokenToHeadersTransform>());
                })
                .AddServiceDiscoveryDestinationResolver();


            return builder;
        }
    }


    extension(HttpContext context)
    {
        /// <summary>Where to go after signing in or out: somewhere in this app, whatever the link said.</summary>
        // WHY only paths: anyone can write a link to /bff/login. If it could name another
        // site, our sign-in would deliver people there.
        public string BuildRedirectUrl(string? returnUrl)
        {
            var path = returnUrl is ['/', ..] ? returnUrl : "/";
            return context.Request.Scheme + "://" + context.Request.Host + context.Request.PathBase + path;
        }
    }
}