import '../shared/styles/global.css';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { configureStore } from '@reduxjs/toolkit';
import React from 'react';
import { createRoot } from 'react-dom/client';
import { Provider } from 'react-redux';
import { BrowserRouter } from 'react-router';
import { notificationsSlice } from '../features/notifications/notificationsSlice';
import App from './App';

const queryClient = new QueryClient();
const store = configureStore({
  reducer: { notifications: notificationsSlice.reducer },
  devTools: import.meta.env.DEV,
});

createRoot(document.getElementById('root')!).render(
  <React.StrictMode>
    <Provider store={store}>
      <QueryClientProvider client={queryClient}>
        <BrowserRouter useTransitions={false}><App /></BrowserRouter>
      </QueryClientProvider>
    </Provider>
  </React.StrictMode>,
);
