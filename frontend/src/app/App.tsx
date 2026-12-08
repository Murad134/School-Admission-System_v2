import { BrowserRouter, Navigate, Route, Routes } from 'react-router-dom';
import { AppLayout } from '../components/AppLayout';
import { SetupPage } from '../features/setup/SetupPage';
import { AdmissionPage } from '../features/admission/AdmissionPage';
import { StudentsPage } from '../features/students/StudentsPage';
import { StudentDetailsPage } from '../features/payments/StudentDetailsPage';
import { DailyCollectionPage } from '../features/reports/DailyCollectionPage';

export function App() {
  return (
    <BrowserRouter>
      <Routes>
        <Route element={<AppLayout />}>
          <Route index element={<Navigate to="/students" replace />} />
          <Route path="/setup" element={<SetupPage />} />
          <Route path="/admission" element={<AdmissionPage />} />
          <Route path="/students" element={<StudentsPage />} />
          <Route path="/students/:studentId" element={<StudentDetailsPage />} />
          <Route path="/collections" element={<DailyCollectionPage />} />
          <Route path="*" element={<Navigate to="/students" replace />} />
        </Route>
      </Routes>
    </BrowserRouter>
  );
}
