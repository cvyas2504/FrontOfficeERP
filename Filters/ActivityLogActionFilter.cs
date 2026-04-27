using Microsoft.AspNetCore.Mvc.Filters;
using FrontOfficeERP.Services;
using System;
using System.Threading.Tasks;

namespace FrontOfficeERP.Filters
{
    public class ActivityLogActionFilter : IAsyncActionFilter
    {
        private readonly UserActivityService _activityService;

        public ActivityLogActionFilter(UserActivityService activityService)
        {
            _activityService = activityService;
        }

        public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {
            // Skip logging for Login page itself
            var controller = context.RouteData.Values["controller"]?.ToString();
            var action = context.RouteData.Values["action"]?.ToString();

            if (controller == "Account" && (action == "Login" || action == "Logout"))
            {
                await next();
                return;
            }

            // Get user info
            var userName = context.HttpContext.Session.GetString("Username") ?? "Anonymous";
            var ipAddress = context.HttpContext.Connection?.RemoteIpAddress?.ToString() ?? "";

            // Build description
            var tableName = controller;
            var description = $"{action} action on {controller}";

            // Log it
            await _activityService.LogActivityAsync(
                userName: userName,
                action: action,
                tableName: tableName,
                description: description,
                ipAddress: ipAddress
            );

            await next();
        }
    }
}
