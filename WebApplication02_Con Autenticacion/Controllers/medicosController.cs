
using Microsoft.AspNet.Identity;
using Microsoft.AspNet.Identity.Owin;
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Entity;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using System.Web;
using System.Web.Mvc;
using WebApplication02_Con_Autenticacion.Models;

namespace WebApplication02_Con_Autenticacion.Controllers
{
    
    public class medicosController : Controller
    {
        private ProyectoVeris_MVC_BD_Context db = new ProyectoVeris_MVC_BD_Context();

        // Helpers que priorizan Session["User"] / Session["IsMedico"] y hacen fallback al principal
        private string GetCurrentUserIdFromSessionOrPrincipal()
        {
            try
            {
                var objUser = Session?["User"] as ApplicationUser;
                if (objUser != null && !string.IsNullOrWhiteSpace(objUser.Id))
                    return objUser.Id;
            }
            catch { /* ignorar y fallback a principal */ }

            return User?.Identity != null ? User.Identity.GetUserId() : null;
        }

        private bool IsMedicoFromSessionOrPrincipal()
        {
            try
            {
                if (Session != null && Session["IsMedico"] != null)
                {
                    if (Session["IsMedico"] is bool b) return b;
                    bool parsed;
                    if (bool.TryParse(Session["IsMedico"].ToString(), out parsed)) return parsed;
                }
            }
            catch { /* ignorar y fallback a principal */ }

            return User != null && User.IsInRole("Medico");
        }

        [Authorize(Roles = "Medico,Paciente,Administrador,Superadmin")]
        // GET: medicos
        public ActionResult Index()
        {
            var medicos = db.medicos.Include(m => m.AspNetUsers).Include(m => m.especialidades).AsQueryable();

            // Si el usuario es Médico (según Session o rol), mostrar sólo su propio registro
            if (IsMedicoFromSessionOrPrincipal())
            {
                var userId = GetCurrentUserIdFromSessionOrPrincipal();
                if (!string.IsNullOrWhiteSpace(userId))
                    medicos = medicos.Where(m => m.IdUsuario == userId);
                else
                    medicos = medicos.Where(m => false); // no mostrar nada si no se identifica el usuario
            }

            return View(medicos.ToList());
        }

        [Authorize(Roles = "Medico,Paciente,Administrador,Superadmin")]
        // GET: medicos/Details/5
        public ActionResult Details(int? id)
        {
            if (id == null)
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);

            medicos medicos = db.medicos.Find(id);
            if (medicos == null)
                return HttpNotFound();

            // Si es Médico, sólo permitir ver su propio registro
            if (IsMedicoFromSessionOrPrincipal())
            {
                var userId = GetCurrentUserIdFromSessionOrPrincipal();
                if (string.IsNullOrWhiteSpace(userId) || !string.Equals(medicos.IdUsuario, userId, StringComparison.OrdinalIgnoreCase))
                    return new HttpStatusCodeResult(HttpStatusCode.Forbidden);
            }

            return View(medicos);
        }

        [Authorize(Roles = "Administrador,Superadmin")]
        // GET: medicos/Create
        public ActionResult Create()
        {
            // Especialidades
            ViewBag.IdEspecialidad = new SelectList(db.especialidades, "IdEspecialidad", "Descripcion");

            // Usuarios disponibles: aquellos que no están ya asignados a un médico o paciente
            var assignedUserIds = db.medicos.Select(m => m.IdUsuario)
                                    .Union(db.pacientes.Select(p => p.IdUsuario))
                                    .Where(id => id != null)
                                    .ToList();

            var availableUsers = db.AspNetUsers
                                   .Where(u => !assignedUserIds.Contains(u.Id))
                                   .ToList();

            // Mostrar UserName en el drop-down
            ViewBag.AvailableUsers = new SelectList(availableUsers, "Id", "UserName");

            return View();
        }

        // POST: medicos/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Administrador,Superadmin")]
        public async Task<ActionResult> Create(medicos model, string selectedUserId, string newUserName, string newUserEmail, string newUserPassword)
        {
            if (!ModelState.IsValid)
            {
                // volver a poblar select lists y volver a la vista con errores
                ViewBag.IdEspecialidad = new SelectList(db.especialidades, "IdEspecialidad", "Descripcion", model.IdEspecialidad);

                var assignedUserIds = db.medicos.Select(m => m.IdUsuario)
                                        .Union(db.pacientes.Select(p => p.IdUsuario))
                                        .Where(id => id != null)
                                        .ToList();
                var availableUsers = db.AspNetUsers
                                       .Where(u => !assignedUserIds.Contains(u.Id))
                                       .ToList();

                ViewBag.AvailableUsers = new SelectList(availableUsers, "Id", "UserName", selectedUserId);

                return View(model);
            }

            // Obtener UserManager desde OWIN (necesario para asignación de roles)
            var userManager = HttpContext.GetOwinContext().GetUserManager<ApplicationUserManager>();

            // Si se escogió un usuario existente, usarlo
            if (!string.IsNullOrWhiteSpace(selectedUserId))
            {
                model.IdUsuario = selectedUserId;

                // Intentar asignar rol "Medico" al usuario existente si no lo tiene
                try
                {
                    if (!await userManager.IsInRoleAsync(selectedUserId, "Medico"))
                    {
                        var roleResult = await userManager.AddToRoleAsync(selectedUserId, "Medico");
                        if (!roleResult.Succeeded)
                        {
                            foreach (var err in roleResult.Errors)
                                ModelState.AddModelError("", err);

                            // repoblar select lists antes de devolver la vista
                            ViewBag.IdEspecialidad = new SelectList(db.especialidades, "IdEspecialidad", "Descripcion", model.IdEspecialidad);
                            var assignedUserIds2 = db.medicos.Select(m => m.IdUsuario)
                                                    .Union(db.pacientes.Select(p => p.IdUsuario))
                                                    .Where(id => id != null)
                                                    .ToList();
                            var availableUsers2 = db.AspNetUsers
                                                   .Where(u => !assignedUserIds2.Contains(u.Id))
                                                   .ToList();
                            ViewBag.AvailableUsers = new SelectList(availableUsers2, "Id", "UserName", selectedUserId);

                            return View(model);
                        }
                    }
                }
                catch (Exception)
                {
                    ModelState.AddModelError("", "No se pudo asignar el rol 'Medico' al usuario seleccionado. Revise la configuración de roles.");
                    ViewBag.IdEspecialidad = new SelectList(db.especialidades, "IdEspecialidad", "Descripcion", model.IdEspecialidad);
                    var assignedUserIds2 = db.medicos.Select(m => m.IdUsuario)
                                            .Union(db.pacientes.Select(p => p.IdUsuario))
                                            .Where(id => id != null)
                                            .ToList();
                    var availableUsers2 = db.AspNetUsers
                                           .Where(u => !assignedUserIds2.Contains(u.Id))
                                           .ToList();
                    ViewBag.AvailableUsers = new SelectList(availableUsers2, "Id", "UserName", selectedUserId);
                    return View(model);
                }
            }
            else
            {
                // Crear nuevo ApplicationUser si se proporcionaron las credenciales
                if (string.IsNullOrWhiteSpace(newUserName) || string.IsNullOrWhiteSpace(newUserEmail) || string.IsNullOrWhiteSpace(newUserPassword))
                {
                    ModelState.AddModelError("", "Debe seleccionar un usuario existente o proporcionar Nombre de usuario, Email y Contraseña para crear uno nuevo.");
                    ViewBag.IdEspecialidad = new SelectList(db.especialidades, "IdEspecialidad", "Descripcion", model.IdEspecialidad);

                    var assignedUserIds = db.medicos.Select(m => m.IdUsuario)
                                            .Union(db.pacientes.Select(p => p.IdUsuario))
                                            .Where(id => id != null)
                                            .ToList();
                    var availableUsers = db.AspNetUsers
                                           .Where(u => !assignedUserIds.Contains(u.Id))
                                           .ToList();
                    ViewBag.AvailableUsers = new SelectList(availableUsers, "Id", "UserName", selectedUserId);

                    return View(model);
                }

                var user = new ApplicationUser { UserName = newUserName, Email = newUserEmail };
                var result = await userManager.CreateAsync(user, newUserPassword);

                if (!result.Succeeded)
                {
                    foreach (var err in result.Errors)
                        ModelState.AddModelError("", err);

                    ViewBag.IdEspecialidad = new SelectList(db.especialidades, "IdEspecialidad", "Descripcion", model.IdEspecialidad);

                    var assignedUserIds = db.medicos.Select(m => m.IdUsuario)
                                            .Union(db.pacientes.Select(p => p.IdUsuario))
                                            .Where(id => id != null)
                                            .ToList();
                    var availableUsers = db.AspNetUsers
                                           .Where(u => !assignedUserIds.Contains(u.Id))
                                           .ToList();
                    ViewBag.AvailableUsers = new SelectList(availableUsers, "Id", "UserName", selectedUserId);

                    return View(model);
                }

                model.IdUsuario = user.Id;

                // Asignar rol "Medico" al usuario recién creado
                try
                {
                    if (!await userManager.IsInRoleAsync(user.Id, "Medico"))
                    {
                        var roleResult = await userManager.AddToRoleAsync(user.Id, "Medico");
                        if (!roleResult.Succeeded)
                        {
                            foreach (var err in roleResult.Errors)
                                ModelState.AddModelError("", err);

                            ViewBag.IdEspecialidad = new SelectList(db.especialidades, "IdEspecialidad", "Descripcion", model.IdEspecialidad);

                            var assignedUserIds2 = db.medicos.Select(m => m.IdUsuario)
                                                    .Union(db.pacientes.Select(p => p.IdUsuario))
                                                    .Where(id => id != null)
                                                    .ToList();
                            var availableUsers2 = db.AspNetUsers
                                                   .Where(u => !assignedUserIds2.Contains(u.Id))
                                                   .ToList();
                            ViewBag.AvailableUsers = new SelectList(availableUsers2, "Id", "UserName", selectedUserId);

                            return View(model);
                        }
                    }
                }
                catch (Exception)
                {
                    ModelState.AddModelError("", "No se pudo asignar el rol 'Medico' al usuario creado. Revise la configuración de roles.");
                    ViewBag.IdEspecialidad = new SelectList(db.especialidades, "IdEspecialidad", "Descripcion", model.IdEspecialidad);

                    var assignedUserIds2 = db.medicos.Select(m => m.IdUsuario)
                                            .Union(db.pacientes.Select(p => p.IdUsuario))
                                            .Where(id => id != null)
                                            .ToList();
                    var availableUsers2 = db.AspNetUsers
                                           .Where(u => !assignedUserIds2.Contains(u.Id))
                                           .ToList();
                    ViewBag.AvailableUsers = new SelectList(availableUsers2, "Id", "UserName", selectedUserId);

                    return View(model);
                }
            }

            db.medicos.Add(model);
            db.SaveChanges();

            return RedirectToAction("Index");
        }

        [Authorize(Roles = "Medico,Paciente,Administrador,Superadmin")]
        // GET: medicos/Edit/5
        public ActionResult Edit(int? id)
        {
            if (id == null)
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);

            medicos medicos = db.medicos.Find(id);
            if (medicos == null)
                return HttpNotFound();

            // Si es Médico, sólo permitir editar su propio registro
            if (IsMedicoFromSessionOrPrincipal())
            {
                var userId = GetCurrentUserIdFromSessionOrPrincipal();
                if (string.IsNullOrWhiteSpace(userId) || !string.Equals(medicos.IdUsuario, userId, StringComparison.OrdinalIgnoreCase))
                    return new HttpStatusCodeResult(HttpStatusCode.Forbidden);
            }

            ViewBag.IdUsuario = new SelectList(db.AspNetUsers, "Id", "UserName", medicos.IdUsuario);
            ViewBag.IdEspecialidad = new SelectList(db.especialidades, "IdEspecialidad", "Descripcion", medicos.IdEspecialidad);
            return View(medicos);
        }

        // POST: medicos/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Medico,Paciente,Administrador,Superadmin")]
        public ActionResult Edit([Bind(Include = "IdMedico,Nombre,Cedula,Edad,Genero,Estatura,Peso,Foto,IdEspecialidad")] medicos model)
        {
            if (!ModelState.IsValid)
            {
                ViewBag.IdUsuario = new SelectList(db.AspNetUsers, "Id", "UserName", model.IdUsuario);
                ViewBag.IdEspecialidad = new SelectList(db.especialidades, "IdEspecialidad", "Descripcion", model.IdEspecialidad);
                return View(model);
            }

            var entity = db.medicos.Find(model.IdMedico);
            if (entity == null)
                return HttpNotFound();

            // Si es Médico, sólo permitir editar su propio registro
            if (IsMedicoFromSessionOrPrincipal())
            {
                var userId = GetCurrentUserIdFromSessionOrPrincipal();
                if (string.IsNullOrWhiteSpace(userId) || !string.Equals(entity.IdUsuario, userId, StringComparison.OrdinalIgnoreCase))
                    return new HttpStatusCodeResult(HttpStatusCode.Forbidden);
            }

            // actualizar solo los campos editables; NO modificar IdUsuario
            entity.Nombre = model.Nombre;
            entity.Foto = model.Foto;
            entity.IdEspecialidad = model.IdEspecialidad;

            db.SaveChanges();
            return RedirectToAction("Index");
        }

        [Authorize(Roles = "Administrador,Superadmin")]
        // GET: medicos/Delete/5
        public ActionResult Delete(int? id)
        {
            if (id == null)
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            medicos medicos = db.medicos.Find(id);
            if (medicos == null)
                return HttpNotFound();
            return View(medicos);
        }

        // POST: medicos/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Administrador,SuperAdmin")]
        public ActionResult DeleteConfirmed(int id)
        {
            medicos medicos = db.medicos.Find(id);
            db.medicos.Remove(medicos);
            db.SaveChanges();
            return RedirectToAction("Index");
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                db.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}