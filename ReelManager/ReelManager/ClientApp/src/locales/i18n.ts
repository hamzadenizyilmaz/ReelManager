import i18n from 'i18next';
import { initReactI18next } from 'react-i18next';

const resources = {
  en: {
    translation: {
      appName: 'ReelManager',
      tagline: 'Electronics Component, Reel & Production Management',
      nav: {
        workspace: 'Workspace',
        dashboard: 'Dashboard',
        notifications: 'Notifications',
        activity: 'Recent Activity',
        componentsSection: 'Component Management',
        allComponents: 'All Components',
        reels: 'Reel Management',
        categories: 'Categories',
        manufacturers: 'Manufacturers',
        packages: 'Packages & Footprints',
        inventorySection: 'Inventory Management',
        stockOverview: 'Stock Overview',
        warehouses: 'Warehouses',
        locations: 'Storage Locations',
        stockMovements: 'Stock Movements',
        reservations: 'Reservations',
        stockCounts: 'Stock Counting',
        lowStock: 'Low Stock',
        expiring: 'Expiring Stock',
        quarantine: 'Quarantine Stock',
        engineeringSection: 'Engineering',
        projects: 'Projects',
        bom: 'BOM Management',
        productionOrders: 'Production Orders',
        procurementSection: 'Procurement',
        suppliers: 'Suppliers',
        purchaseOrders: 'Purchase Orders',
        toolsSection: 'Tools & Integrations',
        componentFinder: 'Component Finder',
        scanner: 'Barcode & QR Scanner',
        labelStudio: 'Label Studio',
        reports: 'Reports & Export',
        integrations: 'Integrations',
        adminSection: 'Administration',
        users: 'Users & Roles',
        apiKeys: 'API Keys & Webhooks',
        auditLogs: 'Audit & Security Logs',
        backup: 'Backup & Restore',
        updates: 'Update Center',
        settings: 'System Settings',
        systemHealth: 'System Health',
        account: 'Account & Security',
        logout: 'Sign Out'
      },
      common: {
        search: 'Search...',
        add: 'Add New',
        save: 'Save',
        cancel: 'Cancel',
        refresh: 'Refresh',
        exportCsv: 'Export CSV',
        exportXlsx: 'Export Excel',
        loading: 'Loading...',
        noData: 'No records found.',
        status: 'Status',
        actions: 'Actions',
        quantity: 'Quantity',
        available: 'Available',
        reserved: 'Reserved',
        warehouse: 'Warehouse',
        location: 'Location'
      },
      auth: {
        signInTitle: 'Sign in to ReelManager',
        signInSubtitle: 'Enter your credentials to access your electronics inventory platform.',
        identifier: 'Email or Username',
        password: 'Password',
        totpCode: 'Two-Factor Code (6 digits)',
        signIn: 'Sign In',
        signingIn: 'Signing in...'
      }
    }
  },
  tr: {
    translation: {
      appName: 'ReelManager',
      tagline: 'Elektronik Komponent, Makara ve Üretim Yönetimi',
      nav: {
        workspace: 'Çalışma Alanı',
        dashboard: 'Kontrol Paneli',
        notifications: 'Bildirimler',
        activity: 'Son Hareketler',
        componentsSection: 'Komponent Yönetimi',
        allComponents: 'Tüm Komponentler',
        reels: 'Makara Yönetimi',
        categories: 'Kategoriler',
        manufacturers: 'Üreticiler',
        packages: 'Kılıf ve Footprint',
        inventorySection: 'Envanter Yönetimi',
        stockOverview: 'Stok Özeti',
        warehouses: 'Depolar',
        locations: 'Depo Lokasyonları',
        stockMovements: 'Stok Hareketleri',
        reservations: 'Rezervasyonlar',
        stockCounts: 'Stok Sayımı',
        lowStock: 'Düşük Stok',
        expiring: 'Son Kullanım Yaklaşan',
        quarantine: 'Karantina Stoku',
        engineeringSection: 'Mühendislik',
        projects: 'Projeler',
        bom: 'BOM Yönetimi',
        productionOrders: 'Üretim Emirleri',
        procurementSection: 'Satın Alma',
        suppliers: 'Tedarikçiler',
        purchaseOrders: 'Satın Alma Siparişleri',
        toolsSection: 'Araçlar ve Entegrasyonlar',
        componentFinder: 'Komponent Arama',
        scanner: 'Barkod ve QR Okuyucu',
        labelStudio: 'Etiket Stüdyosu',
        reports: 'Raporlar ve Dışa Aktarım',
        integrations: 'Entegrasyonlar',
        adminSection: 'Yönetim',
        users: 'Kullanıcılar ve Roller',
        apiKeys: 'API Anahtarları ve Webhooks',
        auditLogs: 'Denetim ve Güvenlik Kayıtları',
        backup: 'Yedekleme ve Geri Yükleme',
        updates: 'Güncelleme Merkezi',
        settings: 'Sistem Ayarları',
        systemHealth: 'Sistem Sağlığı',
        account: 'Hesap ve Güvenlik',
        logout: 'Çıkış Yap'
      },
      common: {
        search: 'Ara...',
        add: 'Yeni Ekle',
        save: 'Kaydet',
        cancel: 'İptal',
        refresh: 'Yenile',
        exportCsv: 'CSV İndir',
        exportXlsx: 'Excel İndir',
        loading: 'Yükleniyor...',
        noData: 'Kayıt bulunamadı.',
        status: 'Durum',
        actions: 'İşlemler',
        quantity: 'Miktar',
        available: 'Kullanılabilir',
        reserved: 'Rezerve',
        warehouse: 'Depo',
        location: 'Lokasyon'
      },
      auth: {
        signInTitle: 'ReelManager Giriş',
        signInSubtitle: 'Elektronik envanter platformuna erişmek için bilgilerinizi girin.',
        identifier: 'E-posta veya Kullanıcı Adı',
        password: 'Parola',
        totpCode: 'İki Aşamalı Doğrulama Kodu (6 hane)',
        signIn: 'Giriş Yap',
        signingIn: 'Giriş yapılıyor...'
      }
    }
  }
};

const savedLang = localStorage.getItem('rm_lang') || 'en';

i18n.use(initReactI18next).init({
  resources,
  lng: savedLang,
  fallbackLng: 'en',
  interpolation: { escapeValue: false }
});

export default i18n;
