"""Test: REST API v1 + VPC Link v2 (mzm6pg) compatibility check.

Throwaway test that creates a minimal REST API, attaches an integration
using VPC Link v2, and deletes everything. Goal: validate that the
`integrationTarget` field works for our setup before committing to the path.
"""
import sys
import boto3
from botocore.exceptions import ClientError

REGION = "us-west-2"
PROFILE = "JackAcity"
VPC_LINK_ID = "mzm6pg"
ALB_DNS = "internal-alb-col-qa-sat-api-integracion-1942889816.us-west-2.elb.amazonaws.com"
ALB_ARN = "arn:aws:elasticloadbalancing:us-west-2:426985588491:loadbalancer/app/alb-col-qa-sat-api-integracion/2ab95918ca3ac678"
TEST_API_NAME = "test-vpclink-v2-compat-DELETE-ME"


def main() -> int:
    session = boto3.Session(profile_name=PROFILE, region_name=REGION)
    api = session.client("apigateway")

    api_id = None
    try:
        print("[1] create-rest-api...")
        resp = api.create_rest_api(
            name=TEST_API_NAME,
            endpointConfiguration={"types": ["REGIONAL"]},
        )
        api_id = resp["id"]
        print(f"    api_id={api_id}")

        print("[2] get-resources (root)...")
        resources = api.get_resources(restApiId=api_id)
        root_id = next(r["id"] for r in resources["items"] if r["path"] == "/")
        print(f"    root_id={root_id}")

        print("[3] put-method ANY...")
        api.put_method(
            restApiId=api_id,
            resourceId=root_id,
            httpMethod="ANY",
            authorizationType="NONE",
        )

        print("[4] put-integration with VPC Link v2 + integrationTarget...")
        api.put_integration(
            restApiId=api_id,
            resourceId=root_id,
            httpMethod="ANY",
            type="HTTP_PROXY",
            integrationHttpMethod="GET",
            uri=f"http://{ALB_DNS}/health",
            connectionType="VPC_LINK",
            connectionId=VPC_LINK_ID,
            integrationTarget=ALB_ARN,
        )
        print("    PASS — integration accepted")
        return 0

    except ClientError as e:
        print(f"    FAIL — {e.response['Error']['Code']}: {e.response['Error']['Message']}")
        return 1
    finally:
        if api_id:
            print(f"[cleanup] delete-rest-api {api_id}")
            try:
                api.delete_rest_api(restApiId=api_id)
            except ClientError as e:
                print(f"    cleanup error: {e}")


if __name__ == "__main__":
    sys.exit(main())
