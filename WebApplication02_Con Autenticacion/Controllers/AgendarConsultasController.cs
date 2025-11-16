using System;
using System.Data.Entity;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Web.Mvc;
using Microsoft.AspNet.Identity;
using WebApplication02_Con_Autenticacion.Models;

namespace WebApplication02_Con_Autenticacion.Controllers
{
    public class AgendarCitasController : Controller
    {
        private ProyectoVeris_MVC_BD_Context db = new ProyectoVeris_MVC_BD_Context();

        #region Métodos Helper de Usuario y Rol

        private string GetCurrentUserIdFromSessionOrPrincipal()
        {
            try
            {
                var objUser = Session?["User"] as ApplicationUser;
                if (objUser != null && !string.IsNullOrWhiteSpace(objUser.Id))
                    return objUser.Id;
            }
            catch { }

            return User?.Identity != null ? User.Identity.GetUserId() : null;
        }

        private bool IsMedicoFromSessionOrPrincipal()
        {
            try
            {
                if (Session != null && Session["IsMedico"] != null)
                {
                    if (Session["IsMedico"] is bool b) return b;
                    if (bool.TryParse(Session["IsMedico"].ToString(), out bool parsed)) return parsed;
                }
            }
            catch { }

            return User != null && User.IsInRole("Medico");
        }

        private bool IsPacienteFromSessionOrPrincipal()
        {
            try
            {
                if (Session != null && Session["IsPaciente"] != null)
                {
                    if (Session["IsPaciente"] is bool b) return b;
                    if (bool.TryParse(Session["IsPaciente"].ToString(), out bool parsed)) return parsed;
                }
            }
            catch { }

            return User != null && User.IsInRole("Paciente");
        }

        #endregion

        #region Métodos de Validación de Citas Médicas

        /// <summary>
        /// Valida que el médico no tenga otra cita en el mismo horario
        /// </summary>
        private bool ExisteConflictoHorarioMedico(int idMedico, DateTime fechaConsulta, TimeSpan horaInicio, TimeSpan horaFin, int? idConsultaExcluir = null)
        {
            var consultasExistentes = db.consultas
                .Where(c => c.IdMedico == idMedico &&
                            DbFunctions.TruncateTime(c.FechaConsulta) == DbFunctions.TruncateTime(fechaConsulta));

            if (idConsultaExcluir.HasValue)
            {
                consultasExistentes = consultasExistentes.Where(c => c.IdConsulta != idConsultaExcluir.Value);
            }

            foreach (var consulta in consultasExistentes)
            {
                if (HorariosSeSuperponen(horaInicio, horaFin, consulta.HI, consulta.HF))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Valida que el paciente no tenga otra cita en el mismo horario (con cualquier médico)
        /// </summary>
        private bool ExisteConflictoHorarioPaciente(int idPaciente, DateTime fechaConsulta, TimeSpan horaInicio, TimeSpan horaFin, int? idConsultaExcluir = null)
        {
            var consultasExistentes = db.consultas
                .Where(c => c.IdPaciente == idPaciente &&
                            DbFunctions.TruncateTime(c.FechaConsulta) == DbFunctions.TruncateTime(fechaConsulta));

            if (idConsultaExcluir.HasValue)
            {
                consultasExistentes = consultasExistentes.Where(c => c.IdConsulta != idConsultaExcluir.Value);
            }

            foreach (var consulta in consultasExistentes)
            {
                if (HorariosSeSuperponen(horaInicio, horaFin, consulta.HI, consulta.HF))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Determina si dos rangos de horarios se superponen
        /// </summary>
        private bool HorariosSeSuperponen(TimeSpan inicio1, TimeSpan fin1, TimeSpan inicio2, TimeSpan fin2)
        {
            return (inicio1 >= inicio2 && inicio1 < fin2) ||
                   (fin1 > inicio2 && fin1 <= fin2) ||
                   (inicio1 <= inicio2 && fin1 >= fin2);
        }

        /// <summary>
        /// Valida horario permitido (matutino 8:00-12:00 o vespertino 12:00-18:00)
        /// </summary>
        private bool EsHorarioValido(TimeSpan horaInicio, TimeSpan horaFin)
        {
            var horarioMatutinoInicio = new TimeSpan(8, 0, 0);
            var horarioMatutinoFin = new TimeSpan(12, 0, 0);
            var horarioVespertinoInicio = new TimeSpan(12, 0, 0);
            var horarioVespertinoFin = new TimeSpan(18, 0, 0);

            bool esMatutino = horaInicio >= horarioMatutinoInicio && horaFin <= horarioMatutinoFin;
            bool esVespertino = horaInicio >= horarioVespertinoInicio && horaFin <= horarioVespertinoFin;

            return esMatutino || esVespertino;
        }

        /// <summary>
        /// Valida que la fecha sea desde hoy en adelante (no permite fechas pasadas)
        /// </summary>
        private bool EsFechaFutura(DateTime fechaConsulta)
        {
            return fechaConsulta.Date >= DateTime.Today;
        }

        /// <summary>
        /// Valida que el año esté en el rango permitido (2000-2030)
        /// </summary>
        private bool EsAnioValido(int anio)
        {
            return anio >= 2000 && anio <= 2030;
        }

        /// <summary>
        /// Valida que sea día laboral (lunes a viernes)
        /// </summary>
        private bool EsDiaLaboral(DateTime fecha)
        {
            return fecha.DayOfWeek != DayOfWeek.Saturday && fecha.DayOfWeek != DayOfWeek.Sunday;
        }

        /// <summary>
        /// Obtiene información detallada sobre conflictos de horario
        /// </summary>
        private string ObtenerDetalleConflicto(int idMedico, int idPaciente, DateTime fechaConsulta, TimeSpan horaInicio, TimeSpan horaFin, int? idConsultaExcluir = null)
        {
            var detalles = new System.Collections.Generic.List<string>();

            // Verificar conflictos con el médico
            var conflictoMedico = db.consultas
                .Include(c => c.pacientes)
                .Where(c => c.IdMedico == idMedico &&
                            DbFunctions.TruncateTime(c.FechaConsulta) == DbFunctions.TruncateTime(fechaConsulta))
                .ToList()
                .Where(c => (!idConsultaExcluir.HasValue || c.IdConsulta != idConsultaExcluir.Value) &&
                            HorariosSeSuperponen(horaInicio, horaFin, c.HI, c.HF))
                .FirstOrDefault();

            if (conflictoMedico != null)
            {
                var nombrePaciente = conflictoMedico.pacientes?.Nombre ?? "Desconocido";
                detalles.Add($"El médico ya tiene una cita con {nombrePaciente} de {conflictoMedico.HI:hh\\:mm} a {conflictoMedico.HF:hh\\:mm}");
            }

            // Verificar conflictos con el paciente
            var conflictoPaciente = db.consultas
                .Include(c => c.medicos)
                .Where(c => c.IdPaciente == idPaciente &&
                            DbFunctions.TruncateTime(c.FechaConsulta) == DbFunctions.TruncateTime(fechaConsulta))
                .ToList()
                .Where(c => (!idConsultaExcluir.HasValue || c.IdConsulta != idConsultaExcluir.Value) &&
                            HorariosSeSuperponen(horaInicio, horaFin, c.HI, c.HF))
                .FirstOrDefault();

            if (conflictoPaciente != null)
            {
                var nombreMedico = conflictoPaciente.medicos?.Nombre ?? "Desconocido";
                detalles.Add($"El paciente ya tiene una cita con Dr. {nombreMedico} de {conflictoPaciente.HI:hh\\:mm} a {conflictoPaciente.HF:hh\\:mm}");
            }

            return detalles.Any() ? string.Join(". ", detalles) : null;
        }

        /// <summary>
        /// Valida todas las reglas de negocio para una cita médica
        /// </summary>
        private bool ValidarCitaMedica(consultas consulta, int? idConsultaExcluir = null)
        {
            bool esValido = true;

            // 1. Validar que la fecha sea desde hoy en adelante
            if (!EsFechaFutura(consulta.FechaConsulta))
            {
                ModelState.AddModelError("FechaConsulta", "No se pueden agendar citas en fechas pasadas. La fecha debe ser desde hoy en adelante.");
                esValido = false;
            }

            // 2. Validar año (2000-2030)
            if (!EsAnioValido(consulta.FechaConsulta.Year))
            {
                ModelState.AddModelError("FechaConsulta", "El año debe estar entre 2000 y 2030");
                esValido = false;
            }

            // 3. Validar que no sea sábado o domingo
            if (!EsDiaLaboral(consulta.FechaConsulta))
            {
                ModelState.AddModelError("FechaConsulta", "No se atiende los sábados ni domingos. Solo días laborables (lunes a viernes)");
                esValido = false;
            }

            // 4. Validar horario permitido
            if (!EsHorarioValido(consulta.HI, consulta.HF))
            {
                ModelState.AddModelError("HI", "La consulta debe estar en horario matutino (8:00-12:00) o vespertino (12:00-18:00)");
                esValido = false;
            }

            // 5. Validar duración de la cita (debe ser 1 hora)
            var duracionCita = consulta.HF - consulta.HI;
            if (duracionCita.TotalHours != consultas.DURACION_CITA_HORAS)
            {
                ModelState.AddModelError("HF", $"Cada cita debe tener una duración de {consultas.DURACION_CITA_HORAS} hora(s)");
                esValido = false;
            }

            // 6. VALIDACIÓN CRÍTICA: Verificar conflicto de horario del médico
            if (ExisteConflictoHorarioMedico(consulta.IdMedico, consulta.FechaConsulta, consulta.HI, consulta.HF, idConsultaExcluir))
            {
                var detalleConflicto = ObtenerDetalleConflicto(consulta.IdMedico, consulta.IdPaciente, consulta.FechaConsulta, consulta.HI, consulta.HF, idConsultaExcluir);
                ModelState.AddModelError("HI", $"Conflicto de horario detectado: {detalleConflicto}");
                esValido = false;
            }

            // 7. VALIDACIÓN CRÍTICA: Verificar conflicto de horario del paciente
            if (ExisteConflictoHorarioPaciente(consulta.IdPaciente, consulta.FechaConsulta, consulta.HI, consulta.HF, idConsultaExcluir))
            {
                var detalleConflicto = ObtenerDetalleConflicto(consulta.IdMedico, consulta.IdPaciente, consulta.FechaConsulta, consulta.HI, consulta.HF, idConsultaExcluir);
                ModelState.AddModelError("HI", $"Conflicto de horario detectado: {detalleConflicto}");
                esValido = false;
            }

            return esValido;
        }

        #endregion

        // GET: AgendarCitas
        [Authorize(Roles = "Medico,Paciente,Administrador,Superadmin")]
        public ActionResult Index()
        {
            var consultas = db.consultas.Include(c => c.pacientes).Include(c => c.medicos).AsQueryable();

            if (IsMedicoFromSessionOrPrincipal())
            {
                var userId = GetCurrentUserIdFromSessionOrPrincipal();
                var medico = db.medicos.FirstOrDefault(m => m.IdUsuario == userId);
                if (medico != null)
                {
                    consultas = consultas.Where(c => c.IdMedico == medico.IdMedico);
                }
                else
                {
                    consultas = consultas.Where(c => false);
                }
            }
            else if (IsPacienteFromSessionOrPrincipal())
            {
                var userId = GetCurrentUserIdFromSessionOrPrincipal();
                var paciente = db.pacientes.FirstOrDefault(p => p.IdUsuario == userId);
                if (paciente != null)
                {
                    consultas = consultas.Where(c => c.IdPaciente == paciente.IdPaciente);
                }
                else
                {
                    consultas = consultas.Where(c => false);
                }
            }

            return View(consultas.OrderBy(c => c.FechaConsulta).ThenBy(c => c.HI).ToList());
        }

        // GET: AgendarCitas/Details/5
        [Authorize(Roles = "Medico,Paciente,Administrador,Superadmin")]
        public ActionResult Details(int? id)
        {
            if (id == null)
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);

            consultas consultas = db.consultas.Find(id);
            if (consultas == null)
                return HttpNotFound();

            if (IsMedicoFromSessionOrPrincipal())
            {
                var userId = GetCurrentUserIdFromSessionOrPrincipal();
                var medico = db.medicos.FirstOrDefault(m => m.IdUsuario == userId);
                if (medico == null || consultas.IdMedico != medico.IdMedico)
                    return new HttpStatusCodeResult(HttpStatusCode.Forbidden);
            }
            else if (IsPacienteFromSessionOrPrincipal())
            {
                var userId = GetCurrentUserIdFromSessionOrPrincipal();
                var paciente = db.pacientes.FirstOrDefault(p => p.IdUsuario == userId);
                if (paciente == null || consultas.IdPaciente != paciente.IdPaciente)
                    return new HttpStatusCodeResult(HttpStatusCode.Forbidden);
            }

            return View(consultas);
        }

        // GET: AgendarCitas/Create
        [Authorize(Roles = "Medico,Paciente,Administrador,Superadmin")]
        public ActionResult Create()
        {
            if (IsMedicoFromSessionOrPrincipal())
            {
                var userId = GetCurrentUserIdFromSessionOrPrincipal();
                var medico = db.medicos.Where(m => m.IdUsuario == userId).ToList();
                ViewBag.IdMedico = new SelectList(medico, "IdMedico", "Nombre");
                ViewBag.MedicoFixed = true;
                ViewBag.IdPaciente = new SelectList(db.pacientes, "IdPaciente", "Nombre");
                ViewBag.PacienteFixed = false;
            }
            else if (IsPacienteFromSessionOrPrincipal())
            {
                var userId = GetCurrentUserIdFromSessionOrPrincipal();
                var paciente = db.pacientes.Where(p => p.IdUsuario == userId).ToList();
                ViewBag.IdPaciente = new SelectList(paciente, "IdPaciente", "Nombre");
                ViewBag.PacienteFixed = true;
                ViewBag.IdMedico = new SelectList(db.medicos, "IdMedico", "Nombre");
                ViewBag.MedicoFixed = false;
            }
            else
            {
                ViewBag.IdMedico = new SelectList(db.medicos, "IdMedico", "Nombre");
                ViewBag.IdPaciente = new SelectList(db.pacientes, "IdPaciente", "Nombre");
                ViewBag.MedicoFixed = false;
                ViewBag.PacienteFixed = false;
            }

            // Pasar la fecha mínima permitida (hoy) a la vista
            ViewBag.FechaMinima = DateTime.Today.ToString("yyyy-MM-dd");

            return View();
        }

        // POST: AgendarCitas/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Medico,Paciente,Administrador,Superadmin")]
        public ActionResult Create([Bind(Include = "IdConsulta,IdMedico,IdPaciente,FechaConsulta,HI,HF,Diagnostico")] consultas consultas)
        {
            // Forzar IdMedico o IdPaciente según el rol del usuario logueado
            if (IsMedicoFromSessionOrPrincipal())
            {
                var userId = GetCurrentUserIdFromSessionOrPrincipal();
                var medico = db.medicos.FirstOrDefault(m => m.IdUsuario == userId);
                if (medico == null)
                    return new HttpStatusCodeResult(HttpStatusCode.Forbidden);
                consultas.IdMedico = medico.IdMedico;
            }
            else if (IsPacienteFromSessionOrPrincipal())
            {
                var userId = GetCurrentUserIdFromSessionOrPrincipal();
                var paciente = db.pacientes.FirstOrDefault(p => p.IdUsuario == userId);
                if (paciente == null)
                    return new HttpStatusCodeResult(HttpStatusCode.Forbidden);
                consultas.IdPaciente = paciente.IdPaciente;
            }

            // Calcular hora de fin automáticamente (1 hora después del inicio)
            consultas.HF = consultas.HI.Add(TimeSpan.FromHours(consultas.DURACION_CITA_HORAS));

            // Validar todas las reglas de negocio
            ValidarCitaMedica(consultas);

            if (ModelState.IsValid)
            {
                try
                {
                    db.consultas.Add(consultas);
                    db.SaveChanges();
                    TempData["SuccessMessage"] = "Cita médica agendada exitosamente";
                    return RedirectToAction("Index");
                }
                catch (System.Data.Entity.Validation.DbEntityValidationException ex)
                {
                    // Capturar errores de validación específicos
                    foreach (var validationErrors in ex.EntityValidationErrors)
                    {
                        foreach (var validationError in validationErrors.ValidationErrors)
                        {
                            string message = string.Format("Propiedad: {0} Error: {1}",
                                validationError.PropertyName,
                                validationError.ErrorMessage);

                            // Agregar el error al ModelState para mostrarlo en la vista
                            ModelState.AddModelError(validationError.PropertyName, validationError.ErrorMessage);

                            // Log para diagnóstico
                            System.Diagnostics.Debug.WriteLine(message);
                        }
                    }

                    TempData["ErrorMessage"] = "Error de validación: Verifique que todos los campos estén correctos.";
                }
                catch (System.Data.Entity.Infrastructure.DbUpdateException ex)
                {
                    // Error de actualización de base de datos
                    System.Diagnostics.Debug.WriteLine("DbUpdateException: " + ex.Message);
                    if (ex.InnerException != null)
                    {
                        System.Diagnostics.Debug.WriteLine("Inner Exception: " + ex.InnerException.Message);
                        if (ex.InnerException.InnerException != null)
                        {
                            System.Diagnostics.Debug.WriteLine("Inner Inner Exception: " + ex.InnerException.InnerException.Message);
                        }
                    }

                    ModelState.AddModelError("", "Error al guardar en la base de datos. Por favor, verifique los datos ingresados.");
                    TempData["ErrorMessage"] = "Error al guardar la cita. Verifique que el médico y el paciente existan.";
                }
                catch (Exception ex)
                {
                    // Cualquier otro error
                    System.Diagnostics.Debug.WriteLine("Exception: " + ex.Message);
                    ModelState.AddModelError("", "Ocurrió un error inesperado: " + ex.Message);
                    TempData["ErrorMessage"] = "Ocurrió un error inesperado al agendar la cita.";
                }
            }
            else
            {
                // Si ModelState no es válido, mostrar los errores
                var errors = ModelState.Values.SelectMany(v => v.Errors);
                foreach (var error in errors)
                {
                    System.Diagnostics.Debug.WriteLine("ModelState Error: " + error.ErrorMessage);
                }
            }

            // Repoblar ViewBags en caso de error
            ConfigurarViewBagsCreate(consultas);
            ViewBag.FechaMinima = DateTime.Today.ToString("yyyy-MM-dd");
            return View(consultas);
        }

        // GET: AgendarCitas/Edit/5
        [Authorize(Roles = "Medico,Paciente,Administrador,Superadmin")]
        public ActionResult Edit(int? id)
        {
            if (id == null)
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);

            consultas consultas = db.consultas.Find(id);
            if (consultas == null)
                return HttpNotFound();

            if (IsMedicoFromSessionOrPrincipal())
            {
                var userId = GetCurrentUserIdFromSessionOrPrincipal();
                var medico = db.medicos.FirstOrDefault(m => m.IdUsuario == userId);
                if (medico == null || consultas.IdMedico != medico.IdMedico)
                    return new HttpStatusCodeResult(HttpStatusCode.Forbidden);
            }
            else if (IsPacienteFromSessionOrPrincipal())
            {
                var userId = GetCurrentUserIdFromSessionOrPrincipal();
                var paciente = db.pacientes.FirstOrDefault(p => p.IdUsuario == userId);
                if (paciente == null || consultas.IdPaciente != paciente.IdPaciente)
                    return new HttpStatusCodeResult(HttpStatusCode.Forbidden);
            }

            ConfigurarViewBagsEdit(consultas);
            ViewBag.FechaMinima = DateTime.Today.ToString("yyyy-MM-dd");
            return View(consultas);
        }

        // POST: AgendarCitas/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Medico,Paciente,Administrador,Superadmin")]
        public ActionResult Edit([Bind(Include = "IdConsulta,IdMedico,IdPaciente,FechaConsulta,HI,HF,Diagnostico")] consultas consultas)
        {
            var entidad = db.consultas.Find(consultas.IdConsulta);
            if (entidad == null)
                return HttpNotFound();

            if (IsMedicoFromSessionOrPrincipal())
            {
                var userId = GetCurrentUserIdFromSessionOrPrincipal();
                var medico = db.medicos.FirstOrDefault(m => m.IdUsuario == userId);
                if (medico == null || entidad.IdMedico != medico.IdMedico)
                    return new HttpStatusCodeResult(HttpStatusCode.Forbidden);
                consultas.IdMedico = entidad.IdMedico;
            }
            else if (IsPacienteFromSessionOrPrincipal())
            {
                var userId = GetCurrentUserIdFromSessionOrPrincipal();
                var paciente = db.pacientes.FirstOrDefault(p => p.IdUsuario == userId);
                if (paciente == null || entidad.IdPaciente != paciente.IdPaciente)
                    return new HttpStatusCodeResult(HttpStatusCode.Forbidden);
                consultas.IdPaciente = entidad.IdPaciente;
            }

            consultas.HF = consultas.HI.Add(TimeSpan.FromHours(consultas.DURACION_CITA_HORAS));

            ValidarCitaMedica(consultas, consultas.IdConsulta);

            if (ModelState.IsValid)
            {
                try
                {
                    entidad.IdMedico = consultas.IdMedico;
                    entidad.IdPaciente = consultas.IdPaciente;
                    entidad.FechaConsulta = consultas.FechaConsulta;
                    entidad.HI = consultas.HI;
                    entidad.HF = consultas.HF;
                    entidad.Diagnostico = consultas.Diagnostico;

                    db.SaveChanges();
                    TempData["SuccessMessage"] = "Cita médica actualizada exitosamente";
                    return RedirectToAction("Index");
                }
                catch (System.Data.Entity.Validation.DbEntityValidationException ex)
                {
                    foreach (var validationErrors in ex.EntityValidationErrors)
                    {
                        foreach (var validationError in validationErrors.ValidationErrors)
                        {
                            string message = string.Format("Propiedad: {0} Error: {1}",
                                validationError.PropertyName,
                                validationError.ErrorMessage);

                            ModelState.AddModelError(validationError.PropertyName, validationError.ErrorMessage);
                            System.Diagnostics.Debug.WriteLine(message);
                        }
                    }

                    TempData["ErrorMessage"] = "Error de validación: Verifique que todos los campos estén correctos.";
                }
                catch (System.Data.Entity.Infrastructure.DbUpdateException ex)
                {
                    System.Diagnostics.Debug.WriteLine("DbUpdateException: " + ex.Message);
                    if (ex.InnerException != null)
                    {
                        System.Diagnostics.Debug.WriteLine("Inner Exception: " + ex.InnerException.Message);
                    }

                    ModelState.AddModelError("", "Error al actualizar en la base de datos.");
                    TempData["ErrorMessage"] = "Error al actualizar la cita.";
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine("Exception: " + ex.Message);
                    ModelState.AddModelError("", "Ocurrió un error inesperado: " + ex.Message);
                    TempData["ErrorMessage"] = "Ocurrió un error inesperado.";
                }
            }

            ConfigurarViewBagsEdit(consultas);
            ViewBag.FechaMinima = DateTime.Today.ToString("yyyy-MM-dd");
            return View(consultas);
        }

        // GET: AgendarCitas/Delete/5
        [Authorize(Roles = "Administrador,Superadmin")]
        public ActionResult Delete(int? id)
        {
            if (id == null)
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);

            consultas consultas = db.consultas.Find(id);
            if (consultas == null)
                return HttpNotFound();

            return View(consultas);
        }

        // POST: AgendarCitas/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Administrador,Superadmin")]
        public ActionResult DeleteConfirmed(int id)
        {
            consultas consultas = db.consultas.Find(id);
            db.consultas.Remove(consultas);
            db.SaveChanges();
            TempData["SuccessMessage"] = "Cita médica eliminada exitosamente";
            return RedirectToAction("Index");
        }

        #region Métodos auxiliares para ViewBags

        private void ConfigurarViewBagsCreate(consultas model = null)
        {
            if (IsMedicoFromSessionOrPrincipal())
            {
                var userId = GetCurrentUserIdFromSessionOrPrincipal();
                var medico = db.medicos.Where(m => m.IdUsuario == userId).ToList();
                ViewBag.IdMedico = new SelectList(medico, "IdMedico", "Nombre", model?.IdMedico);
                ViewBag.MedicoFixed = true;
                ViewBag.IdPaciente = new SelectList(db.pacientes, "IdPaciente", "Nombre", model?.IdPaciente);
                ViewBag.PacienteFixed = false;
            }
            else if (IsPacienteFromSessionOrPrincipal())
            {
                var userId = GetCurrentUserIdFromSessionOrPrincipal();
                var paciente = db.pacientes.Where(p => p.IdUsuario == userId).ToList();
                ViewBag.IdPaciente = new SelectList(paciente, "IdPaciente", "Nombre", model?.IdPaciente);
                ViewBag.PacienteFixed = true;
                ViewBag.IdMedico = new SelectList(db.medicos, "IdMedico", "Nombre", model?.IdMedico);
                ViewBag.MedicoFixed = false;
            }
            else
            {
                ViewBag.IdMedico = new SelectList(db.medicos, "IdMedico", "Nombre", model?.IdMedico);
                ViewBag.IdPaciente = new SelectList(db.pacientes, "IdPaciente", "Nombre", model?.IdPaciente);
                ViewBag.MedicoFixed = false;
                ViewBag.PacienteFixed = false;
            }
        }

        private void ConfigurarViewBagsEdit(consultas model)
        {
            if (IsMedicoFromSessionOrPrincipal())
            {
                var userId = GetCurrentUserIdFromSessionOrPrincipal();
                var medico = db.medicos.Where(m => m.IdUsuario == userId).ToList();
                ViewBag.IdMedico = new SelectList(medico, "IdMedico", "Nombre", model.IdMedico);
                ViewBag.MedicoFixed = true;
                ViewBag.IdPaciente = new SelectList(db.pacientes, "IdPaciente", "Nombre", model.IdPaciente);
                ViewBag.PacienteFixed = false;
            }
            else if (IsPacienteFromSessionOrPrincipal())
            {
                var userId = GetCurrentUserIdFromSessionOrPrincipal();
                var paciente = db.pacientes.Where(p => p.IdUsuario == userId).ToList();
                ViewBag.IdPaciente = new SelectList(paciente, "IdPaciente", "Nombre", model.IdPaciente);
                ViewBag.PacienteFixed = true;
                ViewBag.IdMedico = new SelectList(db.medicos, "IdMedico", "Nombre", model.IdMedico);
                ViewBag.MedicoFixed = false;
            }
            else
            {
                ViewBag.IdMedico = new SelectList(db.medicos, "IdMedico", "Nombre", model.IdMedico);
                ViewBag.IdPaciente = new SelectList(db.pacientes, "IdPaciente", "Nombre", model.IdPaciente);
                ViewBag.MedicoFixed = false;
                ViewBag.PacienteFixed = false;
            }
        }

        #endregion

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