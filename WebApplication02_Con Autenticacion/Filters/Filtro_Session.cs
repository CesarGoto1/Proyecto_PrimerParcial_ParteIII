using System;
using System.Web;
using System.Web.Mvc;
using System.Web.Routing;
using Microsoft.AspNet.Identity;
using Microsoft.AspNet.Identity.EntityFramework;
using WebApplication02_Con_Autenticacion.Models;

namespace WebApplication02_Con_Autenticacion.Filters
{
    public class Filtro_Session : ActionFilterAttribute
    {
        public override void OnActionExecuting(ActionExecutingContext filterContext)
        {
            var http = filterContext.HttpContext;
            var isAuthenticated = http?.User?.Identity?.IsAuthenticated ?? false;

            HttpSessionStateBase session = null;
            try
            {
                session = http?.Session ?? (HttpContext.Current != null ? new HttpSessionStateWrapper(HttpContext.Current.Session) : null);
            }
            catch
            {
                session = null;
            }

            // Si NO está autenticado: limpiar cualquier sesión residual para evitar menús "pegados"
            if (!isAuthenticated)
            {
                try
                {
                    session?.Clear();
                    session?.RemoveAll();
                    // No Abandon aquí (puede romper OWIN), solo limpiar claves
                }
                catch { }
            }

            // Si está autenticado pero no hay marcador en sesión -> intentar restaurar datos ligeros
            var sessionMarker = session != null ? (session["User"] ?? session["UserId"] ?? session["UserName"]) : null;
            if (isAuthenticated && sessionMarker == null && session != null)
            {
                try
                {
                    var userId = http.User.Identity.GetUserId();
                    if (!string.IsNullOrEmpty(userId))
                    {
                        using (var db = new ApplicationDbContext())
                        {
                            var store = new UserStore<ApplicationUser>(db);
                            var manager = new UserManager<ApplicationUser>(store);
                            var user = manager.FindById(userId);
                            if (user != null)
                            {
                                session["User"] = user;
                                session["UserId"] = user.Id;
                                session["UserName"] = user.UserName;

                                session["IsMedico"] = manager.IsInRole(userId, "Medico");
                                session["IsPaciente"] = manager.IsInRole(userId, "Paciente");
                                session["IsAdministrador"] = manager.IsInRole(userId, "Administrador");
                                session["IsSuperadmin"] = manager.IsInRole(userId, "Superadmin");
                            }
                        }
                    }
                }
                catch
                {
                    // no bloquear petición por fallo en restauración
                }
            }

            // Controladores/acciones públicas permitidas
            var controllerName = filterContext.ActionDescriptor.ControllerDescriptor.ControllerName;
            var actionName = filterContext.ActionDescriptor.ActionName;
            var isAccount = string.Equals(controllerName, "Account", StringComparison.OrdinalIgnoreCase);
            var isHomeIndex = string.Equals(controllerName, "Home", StringComparison.OrdinalIgnoreCase)
                              && string.Equals(actionName, "Index", StringComparison.OrdinalIgnoreCase);

            // Si no hay sesión y no está autenticado -> redirigir a Login (salvo rutas públicas)
            sessionMarker = session != null ? (session["User"] ?? session["UserId"] ?? session["UserName"]) : null;
            if (sessionMarker == null && !isAuthenticated)
            {
                if (!isAccount && !isHomeIndex)
                {
                    if (http.Request.IsAjaxRequest())
                    {
                        filterContext.Result = new HttpStatusCodeResult(401, "Sesión requerida");
                    }
                    else
                    {
                        filterContext.Result = new RedirectToRouteResult(
                            new RouteValueDictionary { { "controller", "Account" }, { "action", "Login" } });
                    }
                }
            }
            else
            {
                // Si ya hay sesión y estamos en Account/Login/Registro -> enviar a Home
                if (isAuthenticated && isAccount && (string.Equals(actionName, "Login", StringComparison.OrdinalIgnoreCase) || string.Equals(actionName, "Register", StringComparison.OrdinalIgnoreCase)))
                {
                    filterContext.Result = new RedirectToRouteResult(
                        new RouteValueDictionary { { "controller", "Home" }, { "action", "Index" } });
                }
            }

            base.OnActionExecuting(filterContext);
        }
    }
}