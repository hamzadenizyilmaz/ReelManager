import React from 'react';
import ReactDOM from 'react-dom/client';
import '@/locales/i18n';
import '@/assets/styles/ivory.css';
import App from './App';

ReactDOM.createRoot(document.getElementById('root')!).render(
  <React.StrictMode>
    <App />
  </React.StrictMode>
);
