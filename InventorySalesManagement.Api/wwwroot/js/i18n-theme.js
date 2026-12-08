// Global Enterprise Theme (Light / Dark), Multi-Language (EN / FR / RW), and Active Branch State
(function () {
  const THEME_KEY = "ism_theme";
  const LANG_KEY = "ism_lang";
  const BRANCH_KEY = "ism_branch";

  const TRANSLATIONS = {
    en: {
      brandName: "Inventory & Sales",
      navOverview: "Overview",
      navSales: "Sales",
      navNewSale: "New sale",
      navSalesHistory: "Sales history",
      navInventory: "Inventory",
      navProducts: "Products",
      navCategories: "Categories",
      navBatches: "Stock batches",
      navSuppliers: "Suppliers",
      navReceiveStock: "Receive stock",
      navReceiptHistory: "Receipt history",
      navBranches: "Branches",
      navReports: "Reports",
      navSalesReport: "Sales report",
      navInventoryReport: "Inventory report",
      navAlerts: "Alerts",
      navUsers: "Users",
      navSignOut: "Sign out",
      allBranches: "All branches",
      themeLight: "Light",
      themeDark: "Dark",
      switchThemeTitle: "Switch light / dark theme",
      switchLangTitle: "Switch language",
      switchBranchTitle: "Active branch filter",

      // Login & MFA
      loginWelcome: "Welcome back",
      loginSubtitle: "Sign in to manage your global operations.",
      usernameLabel: "Username",
      passwordLabel: "Password",
      continueBtn: "Continue",
      mfaEnrollHint: "Scan this QR code with an authenticator app (Google Authenticator, Microsoft Authenticator, or Authy), or enter the setup key manually:",
      mfaSetupKey: "Setup key:",
      mfaVerifyPrompt: "Enter the 6-digit code from your enrolled authenticator app for",
      mfaCodeLabel: "Authenticator 6-digit code",
      verifySignInBtn: "Verify & sign in",
      backBtn: "Back",

      // Dashboard
      businessOverview: "Business overview",
      businessSubtitle: "See sales and stock that need your attention.",
      salesWorkspace: "Sales workspace",
      salesSubtitle: "Record a sale and check your stock.",
      newSaleAction: "+ New sale",
      todaySales: "Today's sales",
      last7Days: "Last 7 days",
      lowStockProducts: "Low-stock products",
      lowStockHint: "At or below reorder level",
      expiryAlerts: "Expiry alerts",
      expiryHint: "Within 7 days or expired",
      financialTitle: "Profit and stock loss estimate",
      estimatePill: "Estimate",
      salesRevenue: "Sales revenue",
      costOfStockSold: "Cost of stock sold",
      estimatedExpiryLoss: "Estimated expiry loss",
      afterStockExpiry: "After stock and expiry",
      financialMissing: "Some sales have missing batch cost records.",
      financialNote: "Estimate, not net profit. Rent, wages, taxes and other expenses are not included. Expiry loss uses remaining stock on batches that expired this month.",
      salesActivity: "Sales activity",
      salesActivitySub: "Daily sales value over the last seven days",
      quickAccess: "Quick access",
      quickRecordSale: "Record a sale",
      quickSalesHistory: "Sales history",
      quickBatches: "Stock batches",
      quickReceive: "Receive stock",
      quickProducts: "Manage products",
      quickBranches: "Branches & transfers",
      needsAttention: "Needs attention",
      allAlertsLink: "All alerts →",
      noAlerts: "No stock or expiry alerts right now.",
      stockAtGlance: "Stock at a glance",
      loadingStock: "Loading stock…",
      viewInventoryReport: "View inventory report",

      // Branches & Transfers
      branchesEyebrow: "Enterprise Global Network",
      branchesTitle: "Branches, Warehouses & Stock Transfers",
      branchesSubtitle: "Manage retail branches and regional warehouses worldwide and transfer FEFO stock atomically across locations.",
      totalBranchesMetric: "Active branches",
      countriesMetric: "Countries",
      networkUnitsMetric: "Total stock units",
      transfersMetric: "Completed transfers",
      branchDirectoryTitle: "Branch & warehouse directory",
      addBranchTitle: "Add branch / warehouse",
      editBranchTitle: "Edit branch / warehouse",
      branchCodeLabel: "Branch code",
      branchNameLabel: "Branch name",
      countryLabel: "Country",
      cityLabel: "City",
      addressLabel: "Address",
      currencyLabel: "Currency",
      timeZoneLabel: "Timezone",
      warehouseLabel: "Central warehouse",
      activeLabel: "Active",
      saveBranchBtn: "Save branch",
      resetFormBtn: "Reset",
      transferConsoleTitle: "Inter-branch stock transfer (FEFO)",
      fromBranchLabel: "Source branch",
      toBranchLabel: "Destination branch",
      productLabel: "Product",
      quantityLabel: "Quantity",
      notesLabel: "Transfer notes",
      executeTransferBtn: "Transfer stock",
      branchInventoryTitle: "Branch stock explorer",
      selectBranchPrompt: "Select a branch to inspect stock levels",
      transferHistoryTitle: "Stock transfer audit history",
      thCode: "Code",
      thLocation: "Branch & Location",
      thType: "Type",
      thCurrency: "Currency",
      thUnits: "Available Units",
      thStatus: "Status",
      thActions: "Actions",
      thTransferNo: "Transfer #",
      thRoute: "Route",
      thProduct: "Product",
      thQty: "Qty",
      thBy: "By",
      thDate: "Date",
      thCategory: "Category",
      thAvailable: "Available",
      thExpired: "Expired",
      thNearestExpiry: "Nearest expiry",
      typeWarehouse: "Warehouse",
      typeStore: "Retail store",
      statusActive: "Active",
      statusInactive: "Inactive",
      editBtn: "Edit",
      deactivateBtn: "Deactivate",
      activateBtn: "Activate",
      noTransfersYet: "No stock transfers recorded yet.",
      noBranchInventory: "No active products found.",
      manageUsersTitle: "Manage users",
      manageProductsTitle: "Products & Categories",
      manageStockTitle: "Stock, Suppliers & Receipts",
      reportsTitle: "Business Reports & Alerts",
      newSaleTitle: "Record a sale",
      salesHistoryTitle: "Sales history"
    },

    fr: {
      brandName: "Inventaire & Ventes",
      navOverview: "Aperçu",
      navSales: "Ventes",
      navNewSale: "Nouvelle vente",
      navSalesHistory: "Historique des ventes",
      navInventory: "Stock",
      navProducts: "Produits",
      navCategories: "Catégories",
      navBatches: "Lots de stock",
      navSuppliers: "Fournisseurs",
      navReceiveStock: "Réceptionner du stock",
      navReceiptHistory: "Historique réceptions",
      navBranches: "Succursales",
      navReports: "Rapports",
      navSalesReport: "Rapport des ventes",
      navInventoryReport: "Rapport d'inventaire",
      navAlerts: "Alertes",
      navUsers: "Utilisateurs",
      navSignOut: "Déconnexion",
      allBranches: "Toutes les succursales",
      themeLight: "Clair",
      themeDark: "Sombre",
      switchThemeTitle: "Changer le thème clair / sombre",
      switchLangTitle: "Changer la langue",
      switchBranchTitle: "Filtre de succursale active",

      loginWelcome: "Bon retour",
      loginSubtitle: "Connectez-vous pour gérer vos opérations mondiales.",
      usernameLabel: "Nom d'utilisateur",
      passwordLabel: "Mot de passe",
      continueBtn: "Continuer",
      mfaEnrollHint: "Scannez ce code QR avec une application d'authentification (Google Authenticator, Microsoft Authenticator ou Authy), ou saisissez la clé manuellement :",
      mfaSetupKey: "Clé de configuration :",
      mfaVerifyPrompt: "Saisissez le code à 6 chiffres de votre application d'authentification pour",
      mfaCodeLabel: "Code d'authentification à 6 chiffres",
      verifySignInBtn: "Vérifier et se connecter",
      backBtn: "Retour",

      businessOverview: "Aperçu de l'entreprise",
      businessSubtitle: "Suivez les ventes et le stock qui nécessitent votre attention.",
      salesWorkspace: "Espace de vente",
      salesSubtitle: "Enregistrez une vente et vérifiez votre stock.",
      newSaleAction: "+ Nouvelle vente",
      todaySales: "Ventes du jour",
      last7Days: "7 derniers jours",
      lowStockProducts: "Produits en stock faible",
      lowStockHint: "Au seuil de réapprovisionnement ou en dessous",
      expiryAlerts: "Alertes d'expiration",
      expiryHint: "Dans les 7 jours ou expirés",
      financialTitle: "Estimation du bénéfice et des pertes de stock",
      estimatePill: "Estimation",
      salesRevenue: "Chiffre d'affaires",
      costOfStockSold: "Coût du stock vendu",
      estimatedExpiryLoss: "Perte estimée d'expiration",
      afterStockExpiry: "Après stock et expiration",
      financialMissing: "Certaines ventes ont des coûts de lot manquants.",
      financialNote: "Estimation et non bénéfice net. Loyer, salaires, taxes et autres charges ne sont pas inclus.",
      salesActivity: "Activité des ventes",
      salesActivitySub: "Valeur quotidienne des ventes sur les 7 derniers jours",
      quickAccess: "Accès rapide",
      quickRecordSale: "Enregistrer une vente",
      quickSalesHistory: "Historique des ventes",
      quickBatches: "Lots de stock",
      quickReceive: "Réceptionner du stock",
      quickProducts: "Gérer les produits",
      quickBranches: "Succursales & transferts",
      needsAttention: "À surveiller",
      allAlertsLink: "Toutes les alertes →",
      noAlerts: "Aucune alerte de stock ou d'expiration actuellement.",
      stockAtGlance: "Aperçu du stock",
      loadingStock: "Chargement du stock…",
      viewInventoryReport: "Voir le rapport d'inventaire",

      branchesEyebrow: "Réseau Mondial d'Entreprise",
      branchesTitle: "Succursales, Entrepôts & Transferts de Stock",
      branchesSubtitle: "Gérez vos points de vente et entrepôts régionaux dans le monde entier et transférez le stock en FEFO de manière atomique.",
      totalBranchesMetric: "Succursales actives",
      countriesMetric: "Pays",
      networkUnitsMetric: "Unités en stock",
      transfersMetric: "Transferts effectués",
      branchDirectoryTitle: "Répertoire des succursales et entrepôts",
      addBranchTitle: "Ajouter une succursale / entrepôt",
      editBranchTitle: "Modifier la succursale / entrepôt",
      branchCodeLabel: "Code succursale",
      branchNameLabel: "Nom de la succursale",
      countryLabel: "Pays",
      cityLabel: "Ville",
      addressLabel: "Adresse",
      currencyLabel: "Devise",
      timeZoneLabel: "Fuseau horaire",
      warehouseLabel: "Entrepôt central",
      activeLabel: "Active",
      saveBranchBtn: "Enregistrer",
      resetFormBtn: "Réinitialiser",
      transferConsoleTitle: "Transfert de stock inter-succursales (FEFO)",
      fromBranchLabel: "Succursale source",
      toBranchLabel: "Succursale de destination",
      productLabel: "Produit",
      quantityLabel: "Quantité",
      notesLabel: "Notes de transfert",
      executeTransferBtn: "Transférer le stock",
      branchInventoryTitle: "Explorateur de stock par succursale",
      selectBranchPrompt: "Sélectionnez une succursale pour voir son stock",
      transferHistoryTitle: "Historique d'audit des transferts",
      thCode: "Code",
      thLocation: "Succursale & Lieu",
      thType: "Type",
      thCurrency: "Devise",
      thUnits: "Unités dispo.",
      thStatus: "Statut",
      thActions: "Actions",
      thTransferNo: "Transfert #",
      thRoute: "Trajet",
      thProduct: "Produit",
      thQty: "Qté",
      thBy: "Par",
      thDate: "Date",
      thCategory: "Catégorie",
      thAvailable: "Disponible",
      thExpired: "Expiré",
      thNearestExpiry: "Expiration proche",
      typeWarehouse: "Entrepôt",
      typeStore: "Magasin",
      statusActive: "Active",
      statusInactive: "Inactive",
      editBtn: "Modifier",
      deactivateBtn: "Désactiver",
      activateBtn: "Activer",
      noTransfersYet: "Aucun transfert enregistré pour l'instant.",
      noBranchInventory: "Aucun produit actif trouvé.",
      manageUsersTitle: "Gestion des utilisateurs",
      manageProductsTitle: "Produits & Catégories",
      manageStockTitle: "Stock, Fournisseurs & Réceptions",
      reportsTitle: "Rapports & Alertes",
      newSaleTitle: "Enregistrer une vente",
      salesHistoryTitle: "Historique des ventes"
    },

    rw: {
      brandName: "Ububiko n'Igurisha",
      navOverview: "Incamake",
      navSales: "Igurisha",
      navNewSale: "Igurisha rishya",
      navSalesHistory: "Amateka y'igurisha",
      navInventory: "Ububiko",
      navProducts: "Ibicuruzwa",
      navCategories: "Ibyiciro",
      navBatches: "Ibyiciro by'ububiko",
      navSuppliers: "Abatanga ibicuruzwa",
      navReceiveStock: "Kwakira ibicuruzwa",
      navReceiptHistory: "Amateka y'iyakira",
      navBranches: "Amashami",
      navReports: "Raporo",
      navSalesReport: "Raporo y'igurisha",
      navInventoryReport: "Raporo y'ububiko",
      navAlerts: "Integuza",
      navUsers: "Abakoresha",
      navSignOut: "Sohoka",
      allBranches: "Amashami yose",
      themeLight: "Umucyo",
      themeDark: "Umwijima",
      switchThemeTitle: "Hindura ibara ry'umucyo / umwijima",
      switchLangTitle: "Hindura ururimi",
      switchBranchTitle: "Hitamo ishami ukoreramo",

      loginWelcome: "Murakaza neza",
      loginSubtitle: "Injira kugira ngo ucunge ibikorwa by'ikigo ku isi yose.",
      usernameLabel: "Izina ry'ukoresha",
      passwordLabel: "Ijambo ry'ibanga",
      continueBtn: "Komeza",
      mfaEnrollHint: "Sikana iyi QR ukoresheje porogaramu y'umutekano (Google Authenticator, Microsoft Authenticator cyangwa Authy), cyangwa wandike urufunguzo:",
      mfaSetupKey: "Urufunguzo rwa MFA:",
      mfaVerifyPrompt: "Andika imibare 6 itangwa na porogaramu yawe y'umutekano kuri",
      mfaCodeLabel: "Imibare 6 y'umutekano (MFA)",
      verifySignInBtn: "Emeza & Injira",
      backBtn: "Subira inyuma",

      businessOverview: "Incamake y'ubucuruzi",
      businessSubtitle: "Reba igurisha n'ibicuruzwa bisaba kwitabwaho.",
      salesWorkspace: "Aho gucururiza",
      salesSubtitle: "Andika igurisha rishya kandi ugenzure ububiko.",
      newSaleAction: "+ Igurisha rishya",
      todaySales: "Ibyagurishijwe uyu munsi",
      last7Days: "Iminsi 7 ishize",
      lowStockProducts: "Ibicuruzwa bigiye gushira",
      lowStockHint: "Biri ku rugero rwo gutumiza cyangwa munsi",
      expiryAlerts: "Integuza zo kurangira igihe",
      expiryHint: "Mu minsi 7 cyangwa byarengeje igihe",
      financialTitle: "Ikigereranyo cy'inyungu n'igihombo",
      estimatePill: "Ikigereranyo",
      salesRevenue: "Amafaranga yinjiye",
      costOfStockSold: "Ikiguzi cy'ibyagurishijwe",
      estimatedExpiryLoss: "Igihombo cy'ibyarengeje igihe",
      afterStockExpiry: "Inyungu nyuma y'ikiguzi",
      financialMissing: "Hari igurisha ribura amakuru y'ikiguzi cy'ububiko.",
      financialNote: "Iki ni ikigereranyo, si inyungu nyayo. Ubukode, imishahara n'imisoro ntibirimo.",
      salesActivity: "Imikorere y'igurisha",
      salesActivitySub: "Agaciro k'ibyagurishijwe buri munsi mu minsi 7 ishize",
      quickAccess: "Inzira yihuse",
      quickRecordSale: "Andika igurisha",
      quickSalesHistory: "Amateka y'igurisha",
      quickBatches: "Ibyiciro by'ububiko",
      quickReceive: "Kwakira ibicuruzwa",
      quickProducts: "Gucunga ibicuruzwa",
      quickBranches: "Amashami n'ihererekanya",
      needsAttention: "Ibisaba kwitabwaho",
      allAlertsLink: "Integuza zose →",
      noAlerts: "Nta nteguza z'ububiko cyangwa igihe zihari ubu.",
      stockAtGlance: "Ububiko mu ncamake",
      loadingStock: "Gukurura ububiko…",
      viewInventoryReport: "Reba raporo y'ububiko",

      branchesEyebrow: "Umuyoboro w'Amashami ku Isi Yose",
      branchesTitle: "Amashami, Ububiko & Guhererekanya Ibicuruzwa",
      branchesSubtitle: "Cunga amashami n'ububiko bunini ku isi hose kandi wohereze ibicuruzwa hakurikijwe FEFO.",
      totalBranchesMetric: "Amashami akora",
      countriesMetric: "Ibihugu",
      networkUnitsMetric: "Ibicuruzwa byose biri mu bubiko",
      transfersMetric: "Ihererekanya ryarangiye",
      branchDirectoryTitle: "Urutonde rw'amashami n'ububiko",
      addBranchTitle: "Ongeraho ishami / ububiko",
      editBranchTitle: "Hindura ishami / ububiko",
      branchCodeLabel: "Kode y'ishami",
      branchNameLabel: "Izina ry'ishami",
      countryLabel: "Igihugu",
      cityLabel: "Umujyi",
      addressLabel: "Aderesi",
      currencyLabel: "Ifaranga",
      timeZoneLabel: "Isaha y'akarere",
      warehouseLabel: "Ububiko bunini (Warehouse)",
      activeLabel: "Rirakora",
      saveBranchBtn: "Bika ishami",
      resetFormBtn: "Sukura",
      transferConsoleTitle: "Kohereza ibicuruzwa hagati y'amashami (FEFO)",
      fromBranchLabel: "Ishami ritanga",
      toBranchLabel: "Ishami ryakira",
      productLabel: "Igicuruzwa",
      quantityLabel: "Ingano",
      notesLabel: "Ibisobanuro",
      executeTransferBtn: "Ohereza ibicuruzwa",
      branchInventoryTitle: "Ububiko bw'ishami runaka",
      selectBranchPrompt: "Hitamo ishami urebe ibicuruzwa birimo",
      transferHistoryTitle: "Amateka y'ihererekanya ry'ibicuruzwa",
      thCode: "Kode",
      thLocation: "Ishami n'Aho riherereye",
      thType: "Ubwoko",
      thCurrency: "Ifaranga",
      thUnits: "Ingano ihari",
      thStatus: "Imiterere",
      thActions: "Ibikorwa",
      thTransferNo: "Nomero",
      thRoute: "Inzira",
      thProduct: "Igicuruzwa",
      thQty: "Ingano",
      thBy: "Uwakikoze",
      thDate: "Itariki",
      thCategory: "Icyiciro",
      thAvailable: "Ibihari",
      thExpired: "Byarengeje igihe",
      thNearestExpiry: "Igihe cya vuba",
      typeWarehouse: "Ububiko bunini",
      typeStore: "Iduka",
      statusActive: "Rirakora",
      statusInactive: "Ntirikora",
      editBtn: "Hindura",
      deactivateBtn: "Hagarika",
      activateBtn: "Subizaho",
      noTransfersYet: "Nta hererekanya ry'ibicuruzwa rirakorwa.",
      noBranchInventory: "Nta bicuruzwa bikora byabonetse.",
      manageUsersTitle: "Gucunga abakoresha",
      manageProductsTitle: "Ibicuruzwa n'Ibyiciro",
      manageStockTitle: "Ububiko, Abatanga n'Iyakira",
      reportsTitle: "Raporo n'Integuza",
      newSaleTitle: "Andika igurisha",
      salesHistoryTitle: "Amateka y'igurisha"
    }
  };

  function getSavedTheme() {
    const saved = localStorage.getItem(THEME_KEY);
    if (saved === "dark" || saved === "light") return saved;
    return window.matchMedia && window.matchMedia("(prefers-color-scheme: dark)").matches
      ? "dark"
      : "light";
  }

  function applyTheme(theme) {
    const resolved = theme === "dark" ? "dark" : "light";
    document.documentElement.setAttribute("data-theme", resolved);
    document.documentElement.setAttribute("data-bs-theme", resolved);
    localStorage.setItem(THEME_KEY, resolved);
    window.dispatchEvent(new CustomEvent("ism:theme-changed", { detail: { theme: resolved } }));
    return resolved;
  }

  function getSavedLanguage() {
    const saved = localStorage.getItem(LANG_KEY);
    if (saved && TRANSLATIONS[saved]) return saved;
    return "en";
  }

  function translate(key, fallback) {
    const lang = getSavedLanguage();
    const dict = TRANSLATIONS[lang] || TRANSLATIONS.en;
    return dict[key] || TRANSLATIONS.en[key] || fallback || key;
  }

  function applyTranslations(root) {
    const scope = root || document;
    const lang = getSavedLanguage();
    document.documentElement.lang = lang;

    scope.querySelectorAll("[data-i18n]").forEach((el) => {
      const key = el.getAttribute("data-i18n");
      if (!key) return;
      const text = translate(key, el.textContent);
      el.textContent = text;
    });

    scope.querySelectorAll("[data-i18n-placeholder]").forEach((el) => {
      const key = el.getAttribute("data-i18n-placeholder");
      if (key) el.setAttribute("placeholder", translate(key, el.getAttribute("placeholder") || ""));
    });

    scope.querySelectorAll("[data-i18n-title]").forEach((el) => {
      const key = el.getAttribute("data-i18n-title");
      if (key) el.setAttribute("title", translate(key, el.getAttribute("title") || ""));
    });
  }

  function setLanguage(lang) {
    const resolved = TRANSLATIONS[lang] ? lang : "en";
    localStorage.setItem(LANG_KEY, resolved);
    applyTranslations(document);
    window.dispatchEvent(new CustomEvent("ism:lang-changed", { detail: { lang: resolved } }));
    return resolved;
  }

  function getSelectedBranchId() {
    const raw = localStorage.getItem(BRANCH_KEY);
    const num = Number(raw);
    return Number.isInteger(num) && num > 0 ? num : null;
  }

  function setSelectedBranchId(branchId) {
    const num = Number(branchId);
    if (Number.isInteger(num) && num > 0) {
      localStorage.setItem(BRANCH_KEY, String(num));
    } else {
      localStorage.removeItem(BRANCH_KEY);
    }
    window.dispatchEvent(new CustomEvent("ism:branch-changed", { detail: { branchId: getSelectedBranchId() } }));
  }

  // Expose globally
  window.ismTheme = {
    get: getSavedTheme,
    set: applyTheme,
    toggle: function () {
      return applyTheme(getSavedTheme() === "dark" ? "light" : "dark");
    }
  };
  window.ismI18n = {
    get: getSavedLanguage,
    set: setLanguage,
    t: translate,
    apply: applyTranslations
  };
  window.t = translate;
  window.getSelectedBranchId = getSelectedBranchId;
  window.setSelectedBranchId = setSelectedBranchId;

  // Apply saved theme immediately to prevent flash of unstyled light/dark mode
  applyTheme(getSavedTheme());
  document.addEventListener("DOMContentLoaded", function () {
    applyTranslations(document);
  });
})();
