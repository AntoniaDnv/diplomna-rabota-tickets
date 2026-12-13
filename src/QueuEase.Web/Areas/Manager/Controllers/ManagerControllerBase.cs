using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QueuEase.Data.Seeding;
using QueuEase.Web.Controllers;

namespace QueuEase.Web.Areas.Manager.Controllers;

// Both attributes are inherited by every controller of the area.
[Area("Manager")]
[Authorize(Roles = RoleSeed.Manager)]
public abstract class ManagerControllerBase : StaffControllerBase
{
}
