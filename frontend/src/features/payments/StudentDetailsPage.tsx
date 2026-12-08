import { useParams } from 'react-router-dom';
import { FeaturePlaceholder } from '../../components/FeaturePlaceholder';

export function StudentDetailsPage() {
  const { studentId } = useParams();
  return (
    <FeaturePlaceholder
      title={`Student Details${studentId ? ` (#${studentId})` : ''}`}
      description="Course-wise breakdown, payment receipt issuance, and payment reversals will be wired in the next phase."
    />
  );
}
