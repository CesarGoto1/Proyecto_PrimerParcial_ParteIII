using System;
using System.ComponentModel.DataAnnotations;
using System.Globalization;

namespace WebApplication02_Con_Autenticacion.Models
{
    [MetadataType(typeof(consultasMetadata))]
    public partial class consultas
    {
        public const int DURACION_CITA_HORAS = 1;

        public int Anio => FechaConsulta.Year;

        public int NumeroSemana
        {
            get
            {
                var calendar = CultureInfo.InvariantCulture.Calendar;
                var weekRule = CalendarWeekRule.FirstFourDayWeek;
                var firstDayOfWeek = DayOfWeek.Monday;
                return calendar.GetWeekOfYear(FechaConsulta, weekRule, firstDayOfWeek);
            }
        }

        public int DiaSemana
        {
            get
            {
                int diaSemana = (int)FechaConsulta.DayOfWeek;
                return diaSemana == 0 ? 7 : diaSemana;
            }
        }

        public string NombreDiaSemana
        {
            get
            {
                switch (FechaConsulta.DayOfWeek)
                {
                    case DayOfWeek.Monday: return "Lunes";
                    case DayOfWeek.Tuesday: return "Martes";
                    case DayOfWeek.Wednesday: return "Miércoles";
                    case DayOfWeek.Thursday: return "Jueves";
                    case DayOfWeek.Friday: return "Viernes";
                    case DayOfWeek.Saturday: return "Sábado";
                    case DayOfWeek.Sunday: return "Domingo";
                    default: return "Desconocido";
                }
            }
        }

        public bool EsHorarioMatutino
        {
            get
            {
                var inicioMatutino = new TimeSpan(8, 0, 0);
                var finMatutino = new TimeSpan(12, 0, 0);
                return HI >= inicioMatutino && HF <= finMatutino;
            }
        }

        public bool EsHorarioVespertino
        {
            get
            {
                var inicioVespertino = new TimeSpan(12, 0, 0);
                var finVespertino = new TimeSpan(18, 0, 0);
                return HI >= inicioVespertino && HF <= finVespertino;
            }
        }

        public string FranjaHoraria
        {
            get
            {
                if (EsHorarioMatutino) return "Matutino (8:00 - 12:00)";
                if (EsHorarioVespertino) return "Vespertino (12:00 - 18:00)";
                return "Fuera de horario";
            }
        }

        public bool EsDiaLaboral
        {
            get
            {
                return FechaConsulta.DayOfWeek != DayOfWeek.Saturday &&
                       FechaConsulta.DayOfWeek != DayOfWeek.Sunday;
            }
        }

        public bool EsAnioValido
        {
            get
            {
                return FechaConsulta.Year >= 2000 && FechaConsulta.Year <= 2030;
            }
        }
    }

    public class consultasMetadata
    {
        public int IdConsulta { get; set; }

        [Required(ErrorMessage = "El médico es requerido")]
        public int IdMedico { get; set; }

        [Required(ErrorMessage = "El paciente es requerido")]
        public int IdPaciente { get; set; }

        [Required(ErrorMessage = "La fecha de consulta es requerida")]
        [DataType(DataType.Date)]
        [DisplayFormat(DataFormatString = "{0:dd/MM/yyyy}", ApplyFormatInEditMode = true)]
        public DateTime FechaConsulta { get; set; }

        [Required(ErrorMessage = "La hora de inicio es requerida")]
        [DataType(DataType.Time)]
        [DisplayFormat(DataFormatString = @"{0:hh\:mm}", ApplyFormatInEditMode = true)]
        public TimeSpan HI { get; set; }

        [Required(ErrorMessage = "La hora de fin es requerida")]
        [DataType(DataType.Time)]
        [DisplayFormat(DataFormatString = @"{0:hh\:mm}", ApplyFormatInEditMode = true)]
        public TimeSpan HF { get; set; }

        [StringLength(500, ErrorMessage = "El diagnóstico no puede exceder 500 caracteres")]
        [DataType(DataType.MultilineText)]
        public string Diagnostico { get; set; }
    }
}