using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

using Tsundoku.Client.Features.Dashboard;
using Tsundoku.Client.Features.NotFound;
using Tsundoku.Client.Features.Orders;
using Tsundoku.Client.Features.Scan;
using Tsundoku.Client.Features.Series;
using Tsundoku.Client.Features.Settings;
using Tsundoku.Client.Features.Suggestions;
using Tsundoku.Client.Features.Volumes;
using Tsundoku.Client.Tests.Infrastructure;

namespace Tsundoku.Client.Tests.Features;

/// <summary>
/// Tests the routes and headings of the pages
/// </summary>
public sealed class PageTests : ClientTestContext
{
    #region Properties

    /// <summary>
    /// Pages with their route and heading
    /// </summary>
    public static TheoryData<Type, string, string> Pages => new()
                                                            {
                                                                { typeof(DashboardPage), "/", "Dashboard" },
                                                                { typeof(SeriesListPage), "/series", "Collection" },
                                                                { typeof(AddSeriesPage), "/series/new", "Add series" },
                                                                { typeof(SeriesDetailPage), "/series/{Id:guid}", "Series" },
                                                                { typeof(VolumeDetailPage), "/volumes/{Id:guid}", "Volume" },
                                                                { typeof(OrderListPage), "/orders", "Orders" },
                                                                { typeof(CreateOrderPage), "/orders/new", "New order" },
                                                                { typeof(OrderDetailPage), "/orders/{Id:guid}", "Order" },
                                                                { typeof(ScanPage), "/scan", "Scan" },
                                                                { typeof(SuggestionsPage), "/suggestions", "Suggestions" },
                                                                { typeof(SystemSettingsPage), "/settings/system", "System settings" },
                                                                { typeof(NotFoundPage), "/not-found", "Page not found" }
                                                            };

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Every page has its route, renders its localized heading and sets the document title from the heading
    /// </summary>
    /// <param name="pageType">Type of the page</param>
    /// <param name="route">Expected route</param>
    /// <param name="heading">Expected heading</param>
    [Theory]
    [MemberData(nameof(Pages))]
    public void PageHasRouteAndHeading(Type pageType, string route, string heading)
    {
        var routes = pageType.GetCustomAttributes(typeof(RouteAttribute), false)
                             .Cast<RouteAttribute>()
                             .Select(attribute => attribute.Template);

        Assert.Contains(route, routes);

        var cut = Render(builder =>
                         {
                             builder.OpenComponent<HeadOutlet>(0);
                             builder.CloseComponent();
                             builder.OpenComponent(1, pageType);
                             builder.CloseComponent();
                         });

        Assert.Equal(heading, cut.Find("h1").TextContent);
        cut.WaitForAssertion(() => Assert.Equal($"{heading} – Tsundoku", cut.Find("title").TextContent));
    }

    #endregion // Methods
}