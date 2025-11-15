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
    
    public class pacientesController : Controller
    {
        private ProyectoVeris_MVC_BD_Context db = new ProyectoVeris_MVC_BD_Context();
        private void Generos(string selectedValue = null)
        {
            var items = new List<SelectListItem>
            {
                new SelectListItem { Text = "-- Seleccione --", Value = "" },
                new SelectListItem { Text = "Masculino", Value = "Masculino" },
                new SelectListItem { Text = "Femenino", Value = "Femenino" },
                new SelectListItem { Text = "Gay", Value = "Gay" },
                new SelectListItem { Text = "Lesbiana", Value = "Lesbiana" },
                new SelectListItem { Text = "Transexual", Value = "Transexual" },
                new SelectListItem { Text = "Intesexual", Value = "Intesexual" },
                new SelectListItem { Text = "Bisexual", Value = "Bisexual" }
            };

            ViewBag.Generos = new SelectList(items, "Value", "Text", selectedValue);
        }

        [Authorize(Roles = "Medico,Paciente,Administrador,Superadmin")]
        // GET: pacientes
        public ActionResult Index()
        {
            var pacientes = db.pacientes.Include(p => p.AspNetUsers).AsQueryable();

            // Si el usuario es Paciente, mostrar solo su propio registro
            if (User.IsInRole("Paciente"))
            {
                var userId = User.Identity.GetUserId();
                pacientes = pacientes.Where(p => p.IdUsuario == userId);
            }

            return View(pacientes.ToList());
        }

        [Authorize(Roles = "Medico,Paciente,Administrador,Superadmin")]
        // GET: pacientes/Details/5
        public ActionResult Details(int? id)
        {
            if (id == null)
            {
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            }
            pacientes pacientes = db.pacientes.Find(id);
            if (pacientes == null)
            {
                return HttpNotFound();
            }

            // Si es paciente, sólo permitir ver su propio registro
            if (User.IsInRole("Paciente"))
            {
                var userId = User.Identity.GetUserId();
                if (!string.Equals(pacientes.IdUsuario, userId, StringComparison.OrdinalIgnoreCase))
                {
                    return new HttpStatusCodeResult(HttpStatusCode.Forbidden);
                }
            }

            return View(pacientes);
        }

        [Authorize(Roles = "Administrador,Superadmin")]
        // GET: pacientes/Create
        public ActionResult Create()
        {
            // Usuarios disponibles: aquellos que no están ya asignados a un médico o paciente
            var assignedUserIds = db.medicos.Select(m => m.IdUsuario)
                                    .Union(db.pacientes.Select(p => p.IdUsuario))
                                    .Where(id => id != null)
                                    .ToList();

            var availableUsers = db.AspNetUsers
                                   .Where(u => !assignedUserIds.Contains(u.Id))
                                   .ToList();

            // Mostrar UserName en el drop-down (antes estaba "Email")
            ViewBag.AvailableUsers = new SelectList(availableUsers, "Id", "UserName");

            Generos();

            return View();
        }

        // POST: pacientes/Create
        // Para protegerse de ataques de publicación excesiva, habilite las propiedades específicas a las que quiere enlazarse.
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Administrador,Superadmin")]
        public async Task<ActionResult> Create(pacientes model, string selectedUserId, string newUserName, string newUserEmail, string newUserPassword)
        {
            Generos(model?.Genero);
            if (!ModelState.IsValid)
            {
                // repoblar usuarios disponibles
                var assignedUserIds = db.medicos.Select(m => m.IdUsuario)
                                        .Union(db.pacientes.Select(p => p.IdUsuario))
                                        .Where(id => id != null)
                                        .ToList();
                var availableUsers = db.AspNetUsers
                                       .Where(u => !assignedUserIds.Contains(u.Id))
                                       .ToList();

                // usar UserName como texto mostrado
                ViewBag.AvailableUsers = new SelectList(availableUsers, "Id", "UserName", selectedUserId);

                return View(model);
            }

            // Si se escogió un usuario existente, usarlo
            if (!string.IsNullOrWhiteSpace(selectedUserId))
            {
                model.IdUsuario = selectedUserId;
            }
            else
            {
                // Validar creación de nuevo usuario
                if (string.IsNullOrWhiteSpace(newUserName) || string.IsNullOrWhiteSpace(newUserEmail) || string.IsNullOrWhiteSpace(newUserPassword))
                {
                    ModelState.AddModelError("", "Debe seleccionar un usuario existente o proporcionar Nombre, Email y Contraseña para crear uno nuevo.");

                    var assignedUserIds = db.medicos.Select(m => m.IdUsuario)
                                            .Union(db.pacientes.Select(p => p.IdUsuario))
                                            .Where(id => id != null)
                                            .ToList();
                    var availableUsers = db.AspNetUsers
                                           .Where(u => !assignedUserIds.Contains(u.Id))
                                           .ToList();

                    // corregido: mostrar UserName
                    ViewBag.AvailableUsers = new SelectList(availableUsers, "Id", "UserName", selectedUserId);

                    return View(model);
                }

                var userManager = HttpContext.GetOwinContext().GetUserManager<ApplicationUserManager>();
                var user = new ApplicationUser { UserName = newUserName, Email = newUserEmail };
                var result = await userManager.CreateAsync(user, newUserPassword);

                if (!result.Succeeded)
                {
                    foreach (var err in result.Errors)
                        ModelState.AddModelError("", err);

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

                // Asignar rol "Paciente" automáticamente al usuario creado
                try
                {
                    if (!await userManager.IsInRoleAsync(user.Id, "Paciente"))
                    {
                        var roleResult = await userManager.AddToRoleAsync(user.Id, "Paciente");
                        if (!roleResult.Succeeded)
                        {
                            foreach (var err in roleResult.Errors)
                                ModelState.AddModelError("", err);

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
                    }
                }
                catch (Exception)
                {
                    // No exponer detalles sensibles; añadir mensaje de error amigable
                    ModelState.AddModelError("", "No se pudo asignar el rol 'Paciente' al usuario creado. Revise la configuración de roles.");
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
            }

            db.pacientes.Add(model);

            try
            {
                db.SaveChanges();
                return RedirectToAction("Index");
            }
            catch (System.Data.Entity.Validation.DbEntityValidationException ex)
            {
                // Construir mensajes de validación detallados
                foreach (var eve in ex.EntityValidationErrors)
                {
                    var entityName = eve.Entry.Entity.GetType().Name;
                    foreach (var ve in eve.ValidationErrors)
                    {
                        // Añade error por propiedad de la entidad para que se muestre en la vista
                        var key = string.IsNullOrWhiteSpace(ve.PropertyName) ? "" : ve.PropertyName;
                        ModelState.AddModelError(key, $"{entityName}: {ve.ErrorMessage}");
                    }
                }

                // repoblar usuarios disponibles antes de devolver la vista
                var assignedUserIds2 = db.medicos.Select(m => m.IdUsuario)
                                         .Union(db.pacientes.Select(p => p.IdUsuario))
                                         .Where(id => id != null)
                                         .ToList();
                var availableUsers2 = db.AspNetUsers
                                        .Where(u => !assignedUserIds2.Contains(u.Id))
                                        .ToList();
                ViewBag.AvailableUsers = new SelectList(availableUsers2, "Id", "UserName", selectedUserId);

                // Opcional: registrar o loggear ex.Message/stack para diagnóstico
                // Logger.Error(ex); 

                return View(model);
            }
            catch (Exception)
            {
                // Manejo general: no exponer detalles en producción
                ModelState.AddModelError("", "Se produjo un error al guardar. Revise los datos e inténtelo de nuevo.");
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

        [Authorize(Roles = "Medico,Paciente,Administrador,Superadmin")]
        // GET: pacientes/Edit/5
        public ActionResult Edit(int? id)
        {
            if (id == null)
            {
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            }
            pacientes pacientes = db.pacientes.Find(id);
            if (pacientes == null)
            {
                return HttpNotFound();
            }

            // Si es paciente, sólo permitir editar su propio registro
            if (User.IsInRole("Paciente"))
            {
                var userId = User.Identity.GetUserId();
                if (!string.Equals(pacientes.IdUsuario, userId, StringComparison.OrdinalIgnoreCase))
                {
                    return new HttpStatusCodeResult(HttpStatusCode.Forbidden);
                }
            }

            ViewBag.IdUsuario = new SelectList(db.AspNetUsers, "Id", "UserName", pacientes.IdUsuario);
            Generos(pacientes.Genero);
            return View(pacientes);
        }

        // POST: pacientes/Edit/5
        // Para protegerse de ataques de publicación excesiva, habilite las propiedades específicas a las que quiere enlazarse.
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Medico,Paciente,Administrador,Superadmin")]
        public ActionResult Edit([Bind(Include = "IdPaciente,Nombre,Cedula,Edad,Genero,Estatura,Peso,Foto")] pacientes model)
        {
            Generos(model?.Genero);
            if (!ModelState.IsValid)
            {
                ViewBag.IdUsuario = new SelectList(db.AspNetUsers, "Id", "UserName", model.IdUsuario);
                return View(model);
            }

            var entity = db.pacientes.Find(model.IdPaciente);
            if (entity == null)
                return HttpNotFound();

            // Si es paciente, sólo permitir editar su propio registro
            if (User.IsInRole("Paciente"))
            {
                var userId = User.Identity.GetUserId();
                if (!string.Equals(entity.IdUsuario, userId, StringComparison.OrdinalIgnoreCase))
                {
                    return new HttpStatusCodeResult(HttpStatusCode.Forbidden);
                }
            }

            // actualizar solo los campos editables; NO modificar IdUsuario
            entity.Nombre = model.Nombre;
            entity.Cedula = model.Cedula;
            entity.Edad = model.Edad;
            entity.Genero = model.Genero;
            entity.Estatura = model.Estatura;
            entity.Peso = model.Peso;
            entity.Foto = model.Foto;

            db.SaveChanges();
            return RedirectToAction("Index");
        }

        [Authorize(Roles = "Administrador,Superadmin")]
        // GET: pacientes/Delete/5
        public ActionResult Delete(int? id)
        {
            if (id == null)
            {
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            }
            pacientes pacientes = db.pacientes.Find(id);
            if (pacientes == null)
            {
                return HttpNotFound();
            }
            return View(pacientes);
        }

        // POST: pacientes/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Administrador,Superadmin")]
        public ActionResult DeleteConfirmed(int id)
        {
            pacientes pacientes = db.pacientes.Find(id);
            db.pacientes.Remove(pacientes);
            db.SaveChanges();
            return RedirectToAction("Index");
        }

        public ActionResult AgendarConsultaMedica()
        {
            return View();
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