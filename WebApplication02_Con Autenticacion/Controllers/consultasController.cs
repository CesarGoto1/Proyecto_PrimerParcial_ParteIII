using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Entity;
using System.Linq;
using System.Net;
using System.Web;
using System.Web.Mvc;
using Microsoft.AspNet.Identity;
using WebApplication02_Con_Autenticacion.Models;

namespace WebApplication02_Con_Autenticacion.Controllers
{
    
    public class consultasController : Controller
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

        // GET: consultas
        [Authorize(Roles = "Medico,Superadmin")]
        public ActionResult Index()
        {
            var consultas = db.consultas.Include(c => c.pacientes).Include(c => c.medicos).AsQueryable();

            // Si el usuario es Médico (según Session o rol), filtrar por su IdMedico
            if (IsMedicoFromSessionOrPrincipal())
            {
                var userId = GetCurrentUserIdFromSessionOrPrincipal();
                if (!string.IsNullOrWhiteSpace(userId))
                {
                    var medico = db.medicos.FirstOrDefault(m => m.IdUsuario == userId);
                    if (medico != null)
                    {
                        consultas = consultas.Where(c => c.IdMedico == medico.IdMedico);
                    }
                    else
                    {
                        // Si no hay médico asociado, no mostrar nada
                        consultas = consultas.Where(c => false);
                    }
                }
                else
                {
                    consultas = consultas.Where(c => false);
                }
            }

            return View(consultas.ToList());
        }

        // GET: consultas/Details/5
        [Authorize(Roles = "Medico,Superadmin")]
        public ActionResult Details(int? id)
        {
            if (id == null)
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);

            consultas consultas = db.consultas.Find(id);
            if (consultas == null)
                return HttpNotFound();

            // Si es Medico, sólo permitir ver sus propias consultas
            if (IsMedicoFromSessionOrPrincipal())
            {
                var userId = GetCurrentUserIdFromSessionOrPrincipal();
                var medico = db.medicos.FirstOrDefault(m => m.IdUsuario == userId);
                if (medico == null || consultas.IdMedico != medico.IdMedico)
                    return new HttpStatusCodeResult(HttpStatusCode.Forbidden);
            }

            return View(consultas);
        }

        // GET: consultas/Create
        [Authorize(Roles = "Medico,Superadmin")]
        public ActionResult Create()
        {
            // Si es Medico en sesión, mostrar sólo su propio médico en el dropdown y marcarlo por defecto
            if (IsMedicoFromSessionOrPrincipal())
            {
                var userId = GetCurrentUserIdFromSessionOrPrincipal();
                var medico = db.medicos.Where(m => m.IdUsuario == userId).ToList();
                ViewBag.IdMedico = new SelectList(medico, "IdMedico", "Nombre", medico.FirstOrDefault()?.IdMedico);
                ViewBag.MedicoFixed = true; // flag para la vista si quieres ocultar/mostrar el selector
            }
            else
            {
                ViewBag.IdMedico = new SelectList(db.medicos, "IdMedico", "Nombre");
                ViewBag.MedicoFixed = false;
            }

            ViewBag.IdPaciente = new SelectList(db.pacientes, "IdPaciente", "Nombre");
            return View();
        }

        // POST: consultas/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Medico,Superadmin")]
        public ActionResult Create([Bind(Include = "IdConsulta,IdMedico,IdPaciente,FechaConsulta,HI,HF,Diagnostico")] consultas consultas)
        {
            if (ModelState.IsValid)
            {
                // Si el usuario es Médico, forzar IdMedico según la sesión (evitar que se asigne otro)
                if (IsMedicoFromSessionOrPrincipal())
                {
                    var userId = GetCurrentUserIdFromSessionOrPrincipal();
                    var medico = db.medicos.FirstOrDefault(m => m.IdUsuario == userId);
                    if (medico == null)
                        return new HttpStatusCodeResult(HttpStatusCode.Forbidden);

                    consultas.IdMedico = medico.IdMedico;
                }

                db.consultas.Add(consultas);
                db.SaveChanges();
                return RedirectToAction("Index");
            }

            ViewBag.IdPaciente = new SelectList(db.pacientes, "IdPaciente", "Nombre", consultas.IdPaciente);
            ViewBag.IdMedico = new SelectList(db.medicos, "IdMedico", "Nombre", consultas.IdMedico);
            return View(consultas);
        }

        // GET: consultas/Edit/5
        [Authorize(Roles = "Medico,Superadmin")]
        public ActionResult Edit(int? id)
        {
            if (id == null)
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);

            consultas consultas = db.consultas.Find(id);
            if (consultas == null)
                return HttpNotFound();

            // Si es Medico, sólo permitir editar sus propias consultas
            if (IsMedicoFromSessionOrPrincipal())
            {
                var userId = GetCurrentUserIdFromSessionOrPrincipal();
                var medico = db.medicos.FirstOrDefault(m => m.IdUsuario == userId);
                if (medico == null || consultas.IdMedico != medico.IdMedico)
                    return new HttpStatusCodeResult(HttpStatusCode.Forbidden);

                // mostrar sólo su medico en el select
                ViewBag.IdMedico = new SelectList(db.medicos.Where(m => m.IdMedico == medico.IdMedico), "IdMedico", "Nombre", medico.IdMedico);
                ViewBag.MedicoFixed = true;
            }
            else
            {
                ViewBag.IdMedico = new SelectList(db.medicos, "IdMedico", "Nombre", consultas.IdMedico);
                ViewBag.MedicoFixed = false;
            }

            ViewBag.IdPaciente = new SelectList(db.pacientes, "IdPaciente", "Nombre", consultas.IdPaciente);
            return View(consultas);
        }

        // POST: consultas/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Medico,Superadmin")]
        public ActionResult Edit([Bind(Include = "IdConsulta,IdMedico,IdPaciente,FechaConsulta,HI,HF,Diagnostico")] consultas consultas)
        {
            if (ModelState.IsValid)
            {
                try
                {
                    var entidad = db.consultas.Find(consultas.IdConsulta);
                    if (entidad == null)
                        return HttpNotFound();

                    // Si es Medico, validar pertenencia y evitar que cambie IdMedico
                    if (IsMedicoFromSessionOrPrincipal())
                    {
                        var userId = GetCurrentUserIdFromSessionOrPrincipal();
                        var medico = db.medicos.FirstOrDefault(m => m.IdUsuario == userId);
                        if (medico == null || entidad.IdMedico != medico.IdMedico)
                            return new HttpStatusCodeResult(HttpStatusCode.Forbidden);

                        // No permitir cambiar el IdMedico si quien edita es médico
                        consultas.IdMedico = entidad.IdMedico;
                    }

                    // Actualizar solo las propiedades permitidas
                    entidad.IdMedico = consultas.IdMedico;
                    entidad.IdPaciente = consultas.IdPaciente;
                    entidad.FechaConsulta = consultas.FechaConsulta;
                    entidad.HI = consultas.HI;
                    entidad.HF = consultas.HF;
                    entidad.Diagnostico = consultas.Diagnostico;

                    db.SaveChanges();
                    return RedirectToAction("Index");
                }
                catch (System.Data.Entity.Validation.DbEntityValidationException ex)
                {
                    foreach (var eve in ex.EntityValidationErrors)
                    {
                        foreach (var ve in eve.ValidationErrors)
                        {
                            var msg = $"{ve.PropertyName}: {ve.ErrorMessage}";
                            ModelState.AddModelError(string.Empty, msg);
                            System.Diagnostics.Debug.WriteLine("EF Validation Error: " + msg);
                        }
                    }
                }
                catch (Exception ex)
                {
                    ModelState.AddModelError(string.Empty, ex.Message);
                    System.Diagnostics.Debug.WriteLine("Save Error: " + ex);
                }
            }

            ViewBag.IdPaciente = new SelectList(db.pacientes, "IdPaciente", "Nombre", consultas.IdPaciente);
            ViewBag.IdMedico = new SelectList(db.medicos, "IdMedico", "Nombre", consultas.IdMedico);
            return View(consultas);
        }

        // GET: consultas/Delete/5
        [Authorize(Roles = "Superadmin")]
        public ActionResult Delete(int? id)
        {
            if (id == null)
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);

            consultas consultas = db.consultas.Find(id);
            if (consultas == null)
                return HttpNotFound();

            return View(consultas);
        }

        // POST: consultas/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Superadmin")]
        public ActionResult DeleteConfirmed(int id)
        {
            consultas consultas = db.consultas.Find(id);
            db.consultas.Remove(consultas);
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