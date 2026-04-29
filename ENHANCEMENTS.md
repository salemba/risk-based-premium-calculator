 # backend/Services/PremiumCalculationService.cs (~430 lignes)

  Classe monolithique avec 5 responsabilités distinctes en un seul fichier :
  - Calcul du premium (code original + anti-patterns conservés)
  - Persistance via SQL brut non paramétrisé — injection SQL sur le champ Location
  - Envoi d'email SMTP avec credentials en dur dans le code source
  - Écriture d'audit direct sur fichier (bypass de ILogger)
  - Génération de rapport texte en tant qu'effet de bord du Calculate()
  - Formatage/présentation dans GetFormattedQuoteSummary()
  - Cache statique sans thread-safety ni expiry
  - 5 dépendances injectées dans le constructeur, mais toutes bypassées — les stubs EmailNotificationService, AuditLogService, QuoteRepository sont enregistrés en DI mais jamais appelés
  - Code mort marqué [Obsolete] avec valeur stale (Birmingham 1.40 vs 1.45)
  - Classes helper (RateConfig, LocationRisk, + 3 stubs) dans le même fichier

# backend/Controllers/PremiumController.cs

  Logique métier dans la couche HTTP :
  - Validation métier dupliquée (3ème occurrence après le modèle et le service)
  - Cap tarifaire >£10 000 appliqué ici, laissant MonthlyBreakdown incohérent
  - Log d'audit direct depuis le controller (même pattern que le service)
  - Message d'exception brut retourné au client (information disclosure)
  - Données GetLocations() dupliquées avec une valeur divergente (Birmingham 1.50 vs 1.45 dans le service)

# backend.tests/PremiumCalculationServiceTests.cs

  Faible couverture : 3 tests, aucun ne couvre de logique métier réelle :
  - Test 1 : instanciation d'un modèle (aucune logique)
  - Test 2 : assertion sur des valeurs fixées à la main (ne passe pas par le service)
  - Test 3 : confirme qu'une exception est levée avec des dépendances null — le Assert.ThrowsAny passe au vert sans rien vérifier