# Deploying it, perhaps

Nobody has deployed this. These are notes from thinking about it in December 2026, with one small experiment, so we don't
have to work it out again. There's no plan to do it yet.

The idea is a public demo on a small Kubernetes cluster (k3s) that already has Postgres, run by CloudNativePG, and
Prometheus and Grafana. Argo CD or Flux would keep it up to date from git.

**Tried** and **read** (in somebody's docs) are marked. The rest is what we think.

## What Aspire is for here

Aspire is how we run it on a laptop. What you'd deploy is ordinary .NET services that read ordinary settings: connection
strings, the address of the sign-in provider, where to send telemetry. The AppHost hands them those settings here, and
something else would there. So a company with its own way of deploying can use it.

## What `aspire publish` does

**Tried**, with `Aspire.Hosting.Kubernetes` 17.0.0, in a scratch copy. We made a Helm chart and read it. `helm lint` and
`helm template` were happy. We built no images and installed nothing.

It won't publish our AppHost as it is: "Bind mounts are not supported by the Kubernetes publisher", and it stops. Our NATS
settings, the streams, the fake Accounts Payable and the login page are all folders mounted from the repository.

So we wrote another AppHost, where NATS, the databases and the sign-in provider were somebody else's, and only
our own four were deployed (the BFF, VendorManagement, Catalog and the CritterWatch console):

```csharp
builder.AddKubernetesEnvironment("k8s");
var nats = builder.AddConnectionString("nats");           // not AddNats
var catalogDb = builder.AddConnectionString("catalog-db"); // not AddPostgres
```

That gave each of them a Deployment, a Service, a ConfigMap and a Secret, with the right addresses for each other. The BFF kept its
second port for CritterWatch, and nothing was public. What to watch for:

- **No health probes**, although that AppHost had health checks. Our `/health` is only there in Development too
  (`ServiceDefaults/Extensions.cs`), so some of that is ours to fix.
- **Passwords go in `values.yaml`**, which would be in git. Use Secrets that are already in the cluster. CloudNativePG makes
  one for each database, but we think its ready-made address is a `postgres://` one, which Npgsql doesn't take, so
  build the connection string from the other parts.
- **It adds the Aspire dashboard** and sends all the telemetry there. `WithDashboard(false)` should leave it out. The image it chose is
  from `aspire/nightly`, so choose a version.

## Where we've got to

Make the chart once, put it in a private repository, change it by hand, and let Argo or Flux follow that. This
repository would only make images.

Not chosen, and why:

- **Publishing from our AppHost every time.** It would need two shapes, one for a laptop and one for a cluster, and people read it to learn from.
  If showing `aspire publish` were the point, that would be a good reason to do it.
- **`aspire deploy`.** It installs straight into the cluster, and then git doesn't say what's running.
- **Making the NATS streams as part of a deploy.** That's an admin's job, like making a database. The files in `nats-data/streams` would still say
  what they are, and they have to be there before the services start. Published as it is,
  `nats-streams` would be a Deployment, and Kubernetes would start it again each time it finished.
  Changing a stream is an admin's job too. When the commands moved out of `CATALOG` and `VENDORS`, our NATS kept nothing
  between runs. One that did would have to let the old commands run out first, and `nats-streams` only adds streams.

## What has to change first

- **Sign-in.** Today you click on Mary and you're a manager. It needs a real provider, such as Authentik, and only people
  we've invited. It doesn't have to know what they can do, because the app does.
- **Only the BFF is public.** The services have routes that take messages from anyone who can reach them
  (`Bff.Yarp/Extensions/CritterWatchPort.cs` says why), and NATS has no sign-in
  ([#26](https://github.com/hypertheory-labs/software-center/issues/26)). CritterWatch and any dashboards stay private.
- **The frontend.** It's Vite's development server, behind the BFF. `PublishWithContainerFiles` can put a
  build of it in the BFF's image, and the BFF would have to serve it. The Content Security Policy needs checking again after that.
- **The images.** A Release build has no Wolverine compiler, so its code has to be written first. `build-release.sh` does that, and we don't expect
  Aspire's own image build to.
- **One BFF.** Live updates only reach browsers connected to the process that heard the news
  ([#27](https://github.com/hypertheory-labs/software-center/issues/27)).
- **Made-up people only**, and perhaps start again every so often.
- **CritterWatch's explorers** are off outside Development, and each service has to turn them on (**read**). They show whole events, contacts
  and all ([#37](https://github.com/hypertheory-labs/software-center/issues/37)).

## Where the telemetry goes

This is the question people ask. The short answer:

> The app sends its telemetry to whatever address it's given. On a laptop, Aspire gives it the dashboard's address. In
> production, somebody gives it theirs. The code is the same.

It's one `if` in `ServiceDefaults/Extensions.cs`. When `OTEL_EXPORTER_OTLP_ENDPOINT` is set, everything goes there, and when it isn't, nothing is sent.
ServiceDefaults says what to record. The setting says where it goes.

You'd change ServiceDefaults if Prometheus had to collect from the app itself (it would need a `/metrics` page), if your company
uses a product with its own library, or to record more or less. It's ordinary code in the solution, so it's a good place for a company's house rules.

### Push, pull, and what's in the middle

Our services push. Prometheus usually pulls, and it only keeps metrics. An
[OpenTelemetry Collector](https://opentelemetry.io/docs/collector/) goes between them:

```mermaid
flowchart LR
    services["BFF, VendorManagement, Catalog"] -->|push everything| collector["OpenTelemetry Collector"]
    prometheus["Prometheus: metrics"] -->|pulls| collector
    collector -->|push| tempo["Tempo: traces"]
    collector -.->|later| loki["Loki: logs"]
    grafana["Grafana"] --> prometheus
    grafana --> tempo
    grafana -.-> loki
```

Its settings read much like the picture. **Nobody has run these:**

```yaml
receivers:
  otlp:
    protocols:
      grpc: { endpoint: 0.0.0.0:4317 }   # our services push here

exporters:
  prometheus: { endpoint: 0.0.0.0:8889 } # Prometheus pulls from here
  otlp/tempo: { endpoint: tempo:4317, tls: { insecure: true } }

service:
  pipelines:
    metrics: { receivers: [otlp], exporters: [prometheus] }
    traces:  { receivers: [otlp], exporters: [otlp/tempo] }
```

Then `OTEL_EXPORTER_OTLP_ENDPOINT` is `http://<the collector>:4317`, and Prometheus is told about port 8889.

- **Start with the collector and Tempo.** Following one request from the BFF, through NATS, to a service and back is the best thing this app has to show.
- **Logs can wait.** `kubectl logs` goes a long way. Until there's a pipeline for them, the collector will turn them away.
- **Grafana's Alloy** does the collector's job too. We'd use the plain one, because it isn't tied to a vendor.
- **CritterWatch** can read its numbers from Prometheus (**read**).

## If we pick this up

1. Build the images, and run them somewhere that isn't Development. That needs no cluster, and it's where we know least.
2. Serve the built frontend from the BFF.
3. Use a real sign-in provider.
4. Make the chart again, with whatever Aspire does by then, and fix it by hand.
5. Add the collector and Tempo.
