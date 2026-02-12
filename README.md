# 🏗️ WhatsApp Bot - Constructora XYZ

Backend en C# (ASP.NET Core 8) para un flujo de onboarding conversacional vía WhatsApp Cloud API, diseñado para una empresa de construcción.

## 📐 Arquitectura

```
Usuario WhatsApp
      │
      ▼
Meta Cloud API (webhook)
      │
      ▼
┌─────────────────────────┐
│  ASP.NET Core 8 API     │
│  ┌───────────────────┐  │
│  │ WebhookController │◄─┼── GET  /api/webhook (verificación Meta)
│  │                   │◄─┼── POST /api/webhook (mensajes entrantes)
│  └───────┬───────────┘  │
│          │              │
│  ┌───────▼───────────┐  │
│  │ConversationFlow   │  │  Máquina de estados (9 pasos)
│  │Service            │  │
│  └───────┬───────────┘  │
│          │              │
│  ┌───────▼───────────┐  │
│  │WhatsAppClient     │──┼──► graph.facebook.com (enviar mensajes)
│  │Service            │  │
│  └───────────────────┘  │
│          │              │
│  ┌───────▼───────────┐  │
│  │ EF Core + PgSQL   │──┼──► PostgreSQL (Neon.dev free tier)
│  └───────────────────┘  │
│                         │
│  ┌───────────────────┐  │
│  │ AdminController   │◄─┼── GET /api/admin/clients
│  │                   │◄─┼── GET /api/admin/stats
│  └───────────────────┘  │
└─────────────────────────┘
```

## 💬 Flujo Conversacional

```
Welcome ──► Nombre ──► Tipo Doc ──► Nro Doc ──► Email ──► Ciudad ──► Proyecto ──► Presupuesto ──► Confirmar ──► ✅
   │                                                                                                  │
   ◄──────────────────────────────── "Corregir datos" ◄──────────────────────────────────────────────────┘
```

Cada paso incluye validación de datos y mensajes interactivos (botones y listas).

## 🚀 Inicio Rápido

### Prerrequisitos

- .NET 8 SDK
- Docker y Docker Compose (para PostgreSQL local)
- Cuenta de [Meta for Developers](https://developers.facebook.com/)
- ngrok o similar (para desarrollo local)

### 1. Clonar y configurar

```bash
git clone <tu-repo>
cd whatsapp-backend

# Levantar PostgreSQL con Docker
docker compose up db -d

# Configurar las variables de WhatsApp en appsettings.Development.json
# (ver sección "Configuración de Meta" más abajo)
```

### 2. Ejecutar

```bash
cd src/WhatsAppBot.Api
dotnet ef migrations add InitialCreate
dotnet ef database update
dotnet run
```

La API estará en `http://localhost:5000`. Swagger en `http://localhost:5000/swagger`.

### 3. Exponer localmente con ngrok

```bash
ngrok http 5000
```

Copia la URL HTTPS que te da ngrok (ej: `https://abc123.ngrok-free.app`).

## ⚙️ Configuración de Meta WhatsApp

### Paso 1: Crear app en Meta

1. Ve a [developers.facebook.com](https://developers.facebook.com/)
2. Crea una app tipo **"Business"**
3. Agrega el producto **"WhatsApp"**
4. En WhatsApp → Getting Started, anota:
   - **Phone Number ID**
   - **Temporary Access Token** (o genera uno permanente)

### Paso 2: Configurar Webhook

1. En WhatsApp → Configuration → Webhook:
   - **Callback URL**: `https://tu-dominio.com/api/webhook`
   - **Verify Token**: el mismo valor que pusiste en `WhatsApp:VerifyToken`
2. Suscríbete al campo **"messages"**

### Paso 3: Variables de entorno (producción)

```bash
ConnectionStrings__DefaultConnection=postgresql://user:pass@host/db?sslmode=require
WhatsApp__PhoneNumberId=123456789
WhatsApp__AccessToken=EAAG...
WhatsApp__VerifyToken=mi_token_secreto
```

## 💰 Opciones de Hosting (Bajo Presupuesto)

| Servicio | Tier Gratis | Costo mínimo | Nota |
|----------|-------------|--------------|------|
| **Railway.app** | 500 hrs/mes | ~$5/mes | ✅ Recomendado - deploy desde GitHub |
| **Render.com** | Free tier (spin down) | $7/mes | Buen free tier pero se apaga |
| **Fly.io** | 3 VMs gratis | ~$3/mes | Buena opción para containers |
| **Azure App Service** | F1 (muy limitado) | ~$13/mes (B1) | Si ya tienes Azure |

### Base de datos gratuita

| Servicio | Gratis hasta | Nota |
|----------|-------------|------|
| **Neon.dev** | 512 MB, 0.5 GB RAM | ✅ Recomendado - PostgreSQL serverless |
| **Supabase** | 500 MB | PostgreSQL + extras |
| **PlanetScale** | Deprecado free | MySQL |

### Mi recomendación: **Railway + Neon.dev**

- Railway: deploy directo desde GitHub, ~$5/mes si excedes el free tier
- Neon.dev: PostgreSQL gratis, suficiente para miles de registros
- Total: **$0 - $5/mes** para empezar

## 📚 Endpoints API

### Webhook
- `GET /api/webhook` — Verificación de Meta
- `POST /api/webhook` — Recibe mensajes

### Admin
- `GET /api/admin/clients?completedOnly=true&city=bogota&page=1` — Lista clientes
- `GET /api/admin/clients/{id}` — Detalle de cliente + historial de mensajes
- `GET /api/admin/stats` — Dashboard: totales, por ciudad, por proyecto

### Health
- `GET /health` — Estado del servicio

## 🔒 Seguridad (TODO para producción)

- [ ] Agregar autenticación JWT o API Key al AdminController
- [ ] Validar firma del webhook de Meta (`X-Hub-Signature-256`)
- [ ] Rate limiting
- [ ] HTTPS obligatorio
- [ ] Encriptar datos sensibles en la BD
- [ ] Variables de entorno en secrets manager

## 📁 Estructura del Proyecto

```
whatsapp-backend/
├── src/
│   └── WhatsAppBot.Api/
│       ├── Controllers/
│       │   ├── WebhookController.cs    # Webhook de WhatsApp
│       │   └── AdminController.cs      # API admin
│       ├── Data/
│       │   └── AppDbContext.cs          # EF Core context
│       ├── Models/
│       │   ├── Entities.cs             # Client, MessageLog, ConstructionProject
│       │   └── WhatsAppDtos.cs         # DTOs del API de WhatsApp
│       ├── Services/
│       │   ├── ConversationFlowService.cs  # Máquina de estados
│       │   └── WhatsAppClientService.cs    # Cliente HTTP para enviar mensajes
│       ├── Program.cs
│       ├── appsettings.json
│       └── appsettings.Development.json
├── Dockerfile
├── docker-compose.yml
└── README.md
```

## 🛠️ Personalización

### Cambiar el nombre de la empresa
En `ConversationFlowService.cs`, modifica la constante `CompanyName`.

### Agregar proyectos de construcción
Los proyectos se cargan desde la tabla `ConstructionProjects`. Puedes agregar más vía SQL o crear un endpoint admin.

### Agregar más pasos al flujo
1. Agrega un nuevo valor al enum `ConversationStep`
2. Agrega la propiedad al modelo `Client`
3. Crea el handler en `ConversationFlowService`
4. Genera una nueva migración: `dotnet ef migrations add NuevoCampo`
