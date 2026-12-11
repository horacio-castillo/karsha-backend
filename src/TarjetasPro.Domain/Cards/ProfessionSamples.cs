namespace TarjetasPro.Domain.Cards;

/// <summary>
/// Datos de ejemplo por profesión u oficio: las miniaturas y la vista previa muestran a un plomero como plomero
/// (antes todas decían «Ana López · Diseñadora UX · Estudio Aurora»). También son los servicios sugeridos del editor.
/// Si una profesión no está aquí, se usa el ejemplo de su categoría.
/// </summary>
public static class ProfessionSamples
{
    public record Sample(string Nombre, string Empresa, string Descripcion, string[] Servicios, string Eslogan);

    private static Sample S(string nombre, string empresa, string descripcion, string servicios, string eslogan) =>
        new(nombre, empresa, descripcion, servicios.Split('|'), eslogan);

    private static readonly Dictionary<string, Sample> ByProfession = new(StringComparer.OrdinalIgnoreCase)
    {
        // Salud
        ["Médico / Doctor"] = S("Dr. Luis Herrera", "Consultorio Herrera", "Consulta con tiempo para escucharte y explicarte todo con calma.", "Consulta general|Certificados médicos|Control de presión y azúcar|Visitas a domicilio", "Tu salud en buenas manos"),
        ["Pediatra"] = S("Dra. Sofía García", "Pediatría Pequeños Pasos", "Cuido a tus hijos desde recién nacidos hasta la adolescencia.", "Control del niño sano|Vacunas|Recién nacidos|Urgencias pediátricas", "Crecer sanos y felices"),
        ["Dentista"] = S("Dra. Paola Ríos", "Sonrisa Clara Dental", "Tratamientos sin dolor y con precios claros desde la primera cita.", "Limpieza dental|Resinas|Ortodoncia|Blanqueamiento", "Sonríe con confianza"),
        ["Psicólogo / Terapeuta"] = S("Psic. Daniela Ortiz", "Espacio Calma", "Terapia para adultos y parejas, en consultorio o en línea.", "Terapia individual|Terapia de pareja|Ansiedad y estrés|Sesiones en línea", "Un espacio para ti"),
        ["Veterinario"] = S("MVZ Carlos Peña", "Clínica Patitas", "Atención cariñosa para perros y gatos, con urgencias.", "Consulta y vacunas|Esterilización|Desparasitación|Estética canina", "Porque son familia"),
        ["Nutriólogo / Nutrióloga"] = S("Lic. Laura Méndez", "Nutrición Consciente", "Planes de alimentación reales, sin dietas imposibles.", "Plan de alimentación|Control de peso|Nutrición deportiva|Seguimiento en línea", "Come rico y sano"),
        ["Cardiólogo"] = S("Dr. Arturo Salinas", "Cardiología Salinas", "Cuidamos tu corazón con estudios y seguimiento cercano.", "Consulta cardiológica|Electrocardiograma|Holter|Control de hipertensión", "Cuida tu corazón"),
        ["Dermatólogo / Dermatóloga"] = S("Dra. Mariana Cruz", "Dermatología Cruz", "Diagnóstico y tratamiento de piel, cabello y uñas.", "Acné|Manchas|Revisión de lunares|Caída de cabello", "Piel sana, piel feliz"),
        ["Ginecólogo / Ginecóloga"] = S("Dra. Elena Vargas", "Ginecología Vargas", "Acompaño a la mujer en cada etapa, con trato respetuoso.", "Consulta ginecológica|Control prenatal|Papanicolaou|Ultrasonido", "Cuidado para cada etapa"),
        ["Oftalmólogo / Optometrista"] = S("Dr. Ricardo Lara", "Óptica Visión Clara", "Examen de la vista y lentes listos en pocos días.", "Examen de la vista|Lentes graduados|Lentes de contacto|Revisión infantil", "Mira la vida con claridad"),
        ["Traumatólogo / Ortopedista"] = S("Dr. Fernando Ruiz", "Ortopedia Ruiz", "Lesiones deportivas, fracturas y dolor de articulaciones.", "Lesiones deportivas|Fracturas|Dolor de rodilla|Infiltraciones", "Vuelve a moverte"),
        ["Fisioterapeuta"] = S("Lic. Andrea Soto", "Fisio Movimiento", "Rehabilitación para que vuelvas a moverte sin dolor.", "Rehabilitación|Terapia deportiva|Dolor de espalda|Masaje terapéutico", "Muévete sin dolor"),
        ["Enfermero / Enfermera"] = S("Enf. Rosa Martínez", "Cuidados en Casa", "Cuidado profesional en tu hogar, de día o de noche.", "Inyecciones|Curaciones|Cuidado de adultos mayores|Toma de signos", "Cuidado con cariño"),
        ["Psiquiatra"] = S("Dr. Javier Morales", "Psiquiatría Serenidad", "Atención de ansiedad, depresión y sueño con seguimiento.", "Consulta psiquiátrica|Ansiedad|Depresión|Trastornos del sueño", "Recupera tu tranquilidad"),
        ["Farmacéutico / Farmacia"] = S("Q.F.B. Irma Salazar", "Farmacia San José", "Medicamentos, consulta y entrega a domicilio en tu colonia.", "Medicamentos|Consultorio|Entrega a domicilio|Toma de presión", "Cerca de ti"),
        ["Cirujano plástico"] = S("Dr. Alejandro Ponce", "Cirugía Ponce", "Resultados naturales con cirujano certificado.", "Rinoplastia|Lipoescultura|Aumento de busto|Valoración sin costo", "Resultados naturales"),
        ["Neurólogo"] = S("Dra. Gabriela Núñez", "Neurología Núñez", "Atención de dolor de cabeza, mareos y padecimientos neurológicos.", "Migraña|Epilepsia|Mareos|Electroencefalograma", "Cuidamos tu mente"),
        ["Urólogo"] = S("Dr. Héctor Campos", "Urología Campos", "Consulta urológica con privacidad y trato directo.", "Consulta urológica|Próstata|Cálculos renales|Vasectomía", "Atención discreta"),
        ["Otorrinolaringólogo"] = S("Dr. Sergio Aguilar", "Otorrino Aguilar", "Oído, nariz y garganta para niños y adultos.", "Sinusitis|Pérdida de audición|Amígdalas|Lavado de oído", "Respira y escucha mejor"),
        ["Endocrinólogo"] = S("Dra. Patricia León", "Endocrinología León", "Control de diabetes, tiroides y peso con plan claro.", "Diabetes|Tiroides|Control de peso|Hormonas", "Tu equilibrio importa"),
        ["Laboratorio clínico / Biólogo"] = S("Q.F.B. Hugo Benítez", "Laboratorio Vida", "Análisis clínicos con resultados el mismo día.", "Química sanguínea|Biometría hemática|Pruebas de embarazo|Toma a domicilio", "Resultados confiables"),

        // Legal y contable
        ["Abogado / Notario"] = S("Lic. Andrés Rivera", "Despacho Rivera", "Te acompaño en tu caso con trato cercano y claro.", "Divorcios|Pensiones|Custodia|Testamentos", "Defendemos lo tuyo"),
        ["Contador / Asesor fiscal"] = S("C.P. Mónica Flores", "Flores Contadores", "Tus impuestos al día, sin multas y sin estrés.", "Declaraciones|Facturación|Nómina|Asesoría SAT", "Tus cuentas en orden"),
        ["Asesor financiero"] = S("Lic. Roberto Silva", "Silva Finanzas", "Te ayudo a ahorrar, invertir y planear tu retiro.", "Plan de ahorro|Inversiones|Retiro|Créditos", "Haz crecer tu dinero"),
        ["Agente de seguros"] = S("Lic. Verónica Ramos", "Ramos Seguros", "Seguros a tu medida y te acompaño cuando los necesitas.", "Gastos médicos|Seguro de vida|Seguro de auto|Seguro de casa", "Protege lo que amas"),
        ["Perito / Valuador"] = S("Ing. Tomás Guerrero", "Avalúos Guerrero", "Avalúos y peritajes con validez oficial.", "Avalúo de inmuebles|Avalúo de autos|Peritajes|Dictámenes", "Valor justo"),

        // Belleza y bienestar
        ["Estilista / Maquillista"] = S("Karla Domínguez", "Studio Karla", "Cortes, color y maquillaje para tu día especial.", "Corte y peinado|Color y mechas|Maquillaje|Novias y XV", "Luce increíble"),
        ["Barbero"] = S("Lalo Medina", "Barbería Don Lalo", "Cortes clásicos y modernos, barba con toalla caliente.", "Corte|Barba|Corte y barba|Diseño de ceja", "Estilo que se nota"),
        ["Manicurista / Uñas"] = S("Fer Castillo", "Nails by Fer", "Uñas bonitas y duraderas, con cita y sin esperar.", "Gelish|Acrílico|Pedicure spa|Diseño de uñas", "Tus manos hablan"),
        ["Masajista / Spa"] = S("Lorena Aguirre", "Spa Armonía", "Un momento para ti: relájate y recarga energía.", "Masaje relajante|Masaje descontracturante|Piedras calientes|Paquete en pareja", "Relájate"),
        ["Entrenador personal / Gym"] = S("Coach Iván Reyes", "Reyes Training", "Entrenamientos a tu nivel para que veas resultados.", "Entrenamiento personal|Plan en línea|Pérdida de peso|Fuerza", "Hazlo por ti"),
        ["Instructor de yoga / Pilates"] = S("Ana Paula Gil", "Estudio Prana", "Clases para todos los niveles, en grupo o privadas.", "Yoga|Pilates|Meditación|Clases privadas", "Respira y fluye"),
        ["Cosmetóloga / Faciales"] = S("Cosm. Diana Vega", "Rostro Bello", "Tratamientos faciales para una piel limpia y luminosa.", "Limpieza facial|Hidratación|Peeling|Depilación", "Tu piel, tu brillo"),

        // Comida
        ["Chef / Restaurante"] = S("Chef Jorge Treviño", "La Cocina de Jorge", "Comida casera con sazón de siempre, para comer aquí o llevar.", "Comida corrida|Desayunos|Para llevar|Eventos", "Sabor de casa"),
        ["Pastelero / Repostería"] = S("Abril Montes", "Dulce Abril", "Pasteles y postres por pedido, hechos el mismo día.", "Pasteles personalizados|Cupcakes|Mesas de postres|Galletas decoradas", "Endulza tu día"),
        ["Taquería"] = S("Alberto «Beto» Ramírez", "Tacos Don Beto", "Tacos al pastor, suadero y campechanos desde 1998.", "Tacos al pastor|Suadero|Gringas|Pedidos para fiestas", "El sabor de la esquina"),
        ["Panadería"] = S("Don Manuel Ochoa", "Panadería La Espiga", "Pan dulce y bolillo recién horneado todos los días.", "Pan dulce|Bolillo|Pasteles|Pedidos especiales", "Recién horneado"),
        ["Cafetería"] = S("Alejandra Ruiz", "Café Grano", "Café de especialidad mexicano y algo rico para acompañar.", "Café de especialidad|Bebidas frías|Postres|Desayunos", "Tu pausa favorita"),
        ["Banquetes / Cocina económica"] = S("María «Mary» Juárez", "Banquetes Doña Mary", "Comida para fiestas y eventos, servida y a tiempo.", "Banquetes|Taquizas|Comida económica|Servicio de meseros", "Tu fiesta, nuestro sazón"),

        // Educación
        ["Maestro / Tutor"] = S("Mtra. Claudia Ibarra", "Asesorías Ibarra", "Clases de regularización con paciencia y resultados.", "Matemáticas|Español|Preparación de exámenes|Tareas", "Aprender es posible"),
        ["Profesor de idiomas"] = S("Teacher Mike Torres", "English Way", "Inglés para conversar desde la primera clase.", "Inglés conversacional|Inglés para niños|Preparación TOEFL|Clases en línea", "Habla con confianza"),
        ["Coach / Mentor"] = S("Valeria Sánchez", "Impulso Coaching", "Te ayudo a ordenar tus metas y a cumplirlas.", "Coaching personal|Coaching de negocios|Talleres|Sesiones en línea", "Da el siguiente paso"),
        ["Maestro de música"] = S("Prof. Emiliano Rojas", "Escuela de Música Rojas", "Clases de guitarra, piano y canto para todas las edades.", "Guitarra|Piano|Canto|Clases para niños", "La música te espera"),
        ["Maestra de preescolar"] = S("Mtra. Lucía Fernández", "Pequeños Genios", "Estimulación y aprendizaje a través del juego.", "Estimulación temprana|Preescolar|Cursos de verano|Tareas dirigidas", "Aprender jugando"),
        ["Psicopedagogo"] = S("Lic. Teresa Navarro", "Aprende Feliz", "Apoyo para niños con dificultades de aprendizaje.", "Evaluación psicopedagógica|Dislexia|Atención y TDAH|Orientación a padres", "Cada niño aprende distinto"),

        // Arquitectura e ingeniería
        ["Arquitecto / Ingeniero"] = S("Arq. Pablo Estrada", "Estrada Arquitectura", "Diseñamos y construimos tu casa de principio a fin.", "Diseño de casas|Remodelaciones|Planos y permisos|Supervisión de obra", "Construimos tus ideas"),
        ["Ingeniero civil"] = S("Ing. Mario Delgado", "Delgado Construcciones", "Obra civil con presupuesto claro y entrega a tiempo.", "Construcción|Cálculo estructural|Supervisión|Presupuestos", "Obras que duran"),
        ["Desarrollador de software"] = S("Diego Hernández", "Código Norte", "Páginas web y apps a la medida de tu negocio.", "Páginas web|Tiendas en línea|Apps|Mantenimiento", "Tu negocio en línea"),
        ["Diseñador de interiores"] = S("Regina Moreno", "Moreno Interiores", "Espacios bonitos y funcionales que se sienten tuyos.", "Diseño de interiores|Remodelación|Asesoría de color|Mobiliario", "Espacios con alma"),
        ["Diseñador gráfico"] = S("Sara Jiménez", "Estudio Trazo", "Logos e imagen para que tu negocio se vea profesional.", "Logotipos|Identidad de marca|Redes sociales|Impresos", "Diseño que vende"),
        ["Topógrafo"] = S("Ing. Raúl Cortés", "Topografía Cortés", "Levantamientos y deslindes con equipo de precisión.", "Levantamientos|Deslindes|Planos topográficos|Lotificación", "Medimos con precisión"),
        ["Ingeniero industrial"] = S("Ing. Nadia Castro", "Procesos Castro", "Mejoro los procesos de tu empresa para producir más.", "Mejora de procesos|Control de calidad|Logística|Capacitación", "Haz más con menos"),
        ["Ingeniero mecánico"] = S("Ing. Óscar Medina", "Medina Ingeniería", "Diseño y mantenimiento de maquinaria industrial.", "Mantenimiento|Diseño de piezas|Instalaciones|Asesoría técnica", "Máquinas que no fallan"),

        // Oficios y servicios
        ["Mecánico / Taller"] = S("Alberto Sánchez", "Taller Mecánico Beto", "Diagnóstico honesto y reparación con garantía.", "Frenos|Afinación|Suspensión|Diagnóstico por computadora", "Tu auto en buenas manos"),
        ["Albañil / Construcción"] = S("Maestro Juan Cruz", "Construcciones Cruz", "Obra negra, acabados y remodelación con buen precio.", "Obra negra|Acabados|Bardas|Remodelaciones", "Trabajo bien hecho"),
        ["Servicios generales / Mantenimiento"] = S("Don Ramón Gil", "Mantenimiento Gil", "Arreglos para tu casa o negocio, rápido y limpio.", "Plomería|Electricidad|Pintura|Reparaciones menores", "Lo arreglamos"),
        ["Plomero"] = S("Jorge Hernández", "Plomería Hernández", "Fugas, tinacos y calentadores. Llego hoy mismo.", "Fugas de agua|Tinacos y cisternas|Calentadores|Destapes de drenaje", "Sin fugas, sin problemas"),
        ["Electricista"] = S("Rubén Castañeda", "Instalaciones Rubén", "Instalaciones seguras y reparaciones el mismo día.", "Instalaciones eléctricas|Cortos circuitos|Contactos y apagadores|Iluminación", "Luz segura en tu casa"),
        ["Carpintero"] = S("Julio Valdez", "Carpintería Valdez", "Muebles a la medida de madera sólida.", "Closets|Cocinas integrales|Puertas|Reparación de muebles", "Hecho a mano"),
        ["Jardinero / Paisajista"] = S("Efraín Morales", "Jardines Verdes", "Diseño y mantenimiento de jardines para casa y negocio.", "Mantenimiento de jardín|Poda|Pasto en rollo|Riego", "Tu jardín siempre verde"),
        ["Soldador / Herrero"] = S("Ramiro Juárez", "Herrería Juárez", "Puertas, protecciones y estructuras a la medida.", "Puertas y portones|Protecciones|Barandales|Soldadura", "Fuerte y a tu medida"),
        ["Pintor"] = S("Gerardo Morales", "Pinturas Morales", "Pintura de casas y negocios, limpio y a tiempo.", "Pintura interior|Fachadas|Impermeabilización|Tirol", "Color que renueva"),
        ["Cerrajero"] = S("Isaac Pineda", "Cerrajería 24 h", "Abrimos tu puerta en minutos, de día o de noche.", "Apertura de puertas|Cambio de chapas|Llaves de auto|Cajas fuertes", "Llego en minutos"),
        ["Aire acondicionado / Refrigeración"] = S("Luis Ángel Torres", "Frío Total", "Instalación y mantenimiento de minisplits y refrigeración.", "Instalación de minisplit|Mantenimiento|Recarga de gas|Refrigeradores", "Frescura todo el año"),
        ["Técnico en computadoras"] = S("Kevin Ramírez", "TecnoFix", "Reparo tu computadora y la dejo como nueva.", "Formateo|Limpieza|Cambio de piezas|Recuperación de datos", "Tu equipo como nuevo"),
        ["Reparación de celulares"] = S("Brandon López", "Cel Express", "Cambio de pantalla y batería en menos de una hora.", "Cambio de pantalla|Batería|Centro de carga|Liberaciones", "Listo en una hora"),
        ["Mudanzas y fletes"] = S("Marco Antonio Ríos", "Fletes Rápidos", "Mudanzas locales y foráneas con cuidado de tus cosas.", "Mudanzas|Fletes|Embalaje|Carga y descarga", "Te movemos con cuidado"),
        ["Limpieza y mantenimiento"] = S("Gloria Espinoza", "Brillo Total", "Limpieza profunda para casas, oficinas y locales.", "Limpieza de casas|Oficinas|Lavado de salas|Fin de obra", "Todo brilla"),
        ["Fumigador / Control de plagas"] = S("Arturo Bravo", "Fumigaciones Seguras", "Adiós cucarachas y chinches, con productos seguros.", "Cucarachas|Chinches|Roedores|Termitas", "Hogar libre de plagas"),
        ["Costurera / Sastre"] = S("Guadalupe «Lupe» Reyes", "Costura Doña Lupe", "Arreglos y confección de ropa a la medida.", "Arreglos de ropa|Bastillas|Vestidos a la medida|Uniformes", "Te queda perfecto"),

        // Eventos y entretenimiento
        ["Fotógrafo / Video"] = S("Mateo Luna", "Luna Foto y Video", "Fotos y video para que tu evento se recuerde siempre.", "Bodas|XV años|Sesiones de fotos|Video con dron", "Momentos que se quedan"),
        ["Payaso"] = S("Chispita", "Show de Chispita", "Risas, juegos y magia para fiestas infantiles.", "Show de payaso|Magia|Globoflexia|Juegos", "Diversión garantizada"),
        ["Animador infantil"] = S("Montse Arellano", "Animaciones Arcoíris", "Fiestas infantiles con juegos, música y personajes.", "Animación|Personajes|Pinta caritas|Juegos y concursos", "Fiestas inolvidables"),
        ["DJ / Sonido para eventos"] = S("Max Villalobos", "Max Sound", "Música, luces y ambiente para que nadie deje de bailar.", "DJ para bodas|XV años|Iluminación|Pantallas", "Que no pare la fiesta"),
        ["Mariachi / Músico"] = S("Rodrigo Reyes", "Mariachi Los Reyes", "Serenatas y eventos con mariachi completo.", "Serenatas|Bodas|Misas|Fiestas", "Música que emociona"),
        ["Organizador de eventos"] = S("Valentina Ochoa", "Eventos Ochoa", "Planeo tu evento de principio a fin para que solo disfrutes.", "Bodas|XV años|Eventos corporativos|Decoración", "Tú disfruta, yo organizo"),

        // Comercio
        ["Tienda / Negocio local"] = S("Doña Carmen Lozano", "Abarrotes La Esquina", "Todo lo que necesitas cerca de casa, con servicio a domicilio.", "Abarrotes|Bebidas|Recargas|Entrega a domicilio", "Tu tienda de confianza"),
        ["Agente inmobiliario"] = S("Lic. Adriana Paz", "Paz Bienes Raíces", "Te ayudo a vender, comprar o rentar sin complicaciones.", "Venta de casas|Rentas|Avalúos|Créditos hipotecarios", "Tu nuevo hogar te espera"),
        ["Marketing digital / Community manager"] = S("Camila Robles", "Agencia Pulso", "Redes sociales que atraen clientes de verdad.", "Manejo de redes|Publicidad en Facebook|Contenido|Fotos de producto", "Haz crecer tu marca"),
        ["Florería"] = S("Fernanda Ibáñez", "Florería Pétalos", "Arreglos florales para cada ocasión, con entrega el mismo día.", "Ramos|Arreglos para eventos|Coronas|Entrega a domicilio", "Dilo con flores"),
        ["Boutique de ropa"] = S("Isabel Bautista", "Boutique Bella", "Ropa y accesorios de moda a buen precio.", "Ropa de dama|Accesorios|Calzado|Apartados", "Viste tu estilo"),
    };

    private static readonly Dictionary<string, Sample> ByCategory = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Salud"] = ByProfession["Médico / Doctor"],
        ["Legal y contable"] = ByProfession["Abogado / Notario"],
        ["Belleza y bienestar"] = ByProfession["Estilista / Maquillista"],
        ["Comida"] = ByProfession["Chef / Restaurante"],
        ["Educación"] = ByProfession["Maestro / Tutor"],
        ["Arquitectura e ingeniería"] = ByProfession["Arquitecto / Ingeniero"],
        ["Oficios y servicios"] = ByProfession["Servicios generales / Mantenimiento"],
        ["Eventos y entretenimiento"] = ByProfession["Organizador de eventos"],
        ["Comercio"] = ByProfession["Tienda / Negocio local"],
    };

    public static IReadOnlyDictionary<string, Sample> All => ByProfession;

    public static Sample? For(string? profession, string? category) =>
        profession is { Length: > 0 } && ByProfession.TryGetValue(profession.Trim(), out var s) ? s
        : category is { Length: > 0 } && ByCategory.TryGetValue(category.Trim(), out var c) ? c
        : null;

    /// <summary>Los campos de ejemplo que cambian por profesión (los demás siguen siendo los genéricos).</summary>
    public static Dictionary<string, string>? Fields(string? profession, string? category)
    {
        if (For(profession, category) is not { } s) return null;
        var slug = SlugRules.Normalize(s.Empresa).Replace("-", "");
        return new()
        {
            ["nombre"] = s.Nombre,
            ["empresa"] = s.Empresa,
            ["descripcion"] = s.Descripcion,
            ["servicios"] = string.Join('\n', s.Servicios),
            ["eslogan"] = s.Eslogan,
            ["email"] = $"contacto@{slug}.mx",
            ["web"] = $"https://{slug}.mx",
            ["facebook"] = $"https://facebook.com/{slug}",
            ["instagram"] = $"https://instagram.com/{slug}",
        };
    }
}
