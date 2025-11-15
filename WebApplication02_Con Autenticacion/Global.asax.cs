using Microsoft.AspNet.Identity;
using Microsoft.AspNet.Identity.EntityFramework;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using System.Web.Mvc;
using System.Web.Optimization;
using System.Web.Routing;
using WebApplication02_Con_Autenticacion.Models;

namespace WebApplication02_Con_Autenticacion
{
    public class MvcApplication : System.Web.HttpApplication
    {
        protected void Application_Start()
        {
            AreaRegistration.RegisterAllAreas();
            FilterConfig.RegisterGlobalFilters(GlobalFilters.Filters);
            RouteConfig.RegisterRoutes(RouteTable.Routes);
            BundleConfig.RegisterBundles(BundleTable.Bundles);

            ApplicationDbContext db = new ApplicationDbContext();

            // IMPORTANTE: crear roles antes de asignar permisos
            CrearRoles(db);
            CrearUsuarios(db);
            AsignarPermiso(db);

            db.Dispose();
        }

        private void CrearUsuarios(ApplicationDbContext db)
        {
            var userManager = new UserManager<ApplicationUser>(new UserStore<ApplicationUser>(db));

            // Permitir la contraseña "123" ajustando el validador sin cambiar la estructura
            userManager.PasswordValidator = new PasswordValidator
            {
                RequiredLength = 1,
                RequireDigit = false,
                RequireLowercase = false,
                RequireUppercase = false,
                RequireNonLetterOrDigit = false
            };

            var user = userManager.FindByName("superadmin");
            if (user == null)
            {
                user = new ApplicationUser
                {
                    UserName = "superadmin",
                    Email = "superadmin@hotmail.com"
                };
                userManager.Create(user, "123");
            }

            var userAdm = userManager.FindByName("ADM");
            if (userAdm == null)
            {
                userAdm = new ApplicationUser
                {
                    UserName = "ADM",
                    Email = "administrador@gmail.com"
                };
                userManager.Create(userAdm, "123");
            }
        }

        private void AsignarPermiso(ApplicationDbContext db)
        {
            var userManager = new UserManager<ApplicationUser>(new UserStore<ApplicationUser>(db));
            var roleManager = new RoleManager<IdentityRole>(new RoleStore<IdentityRole>(db));

            var superadmin = userManager.FindByName("superadmin");
            if (superadmin != null)
            {
                if (!userManager.IsInRole(superadmin.Id, "Superadmin"))
                {
                    userManager.AddToRole(superadmin.Id, "Superadmin");
                }
            }

            var administrador = userManager.FindByName("ADM");
            if (administrador != null)
            {
                if (!userManager.IsInRole(administrador.Id, "Administrador"))
                {
                    userManager.AddToRole(administrador.Id, "Administrador");
                }
            }
        }

        private void CrearRoles(ApplicationDbContext db)
        {
            var roleManager = new RoleManager<IdentityRole>(new RoleStore<IdentityRole>(db));
            string[] roles = { "Superadmin", "Administrador", "Medico", "Paciente" };
            foreach (var r in roles)
            {
                if (!roleManager.RoleExists(r))
                {
                    roleManager.Create(new IdentityRole(r));
                }
            }
        }
    }
}